#!/usr/bin/env python3
"""
Organizes the generated SQL into a clean, per-machine folder layout so each machine's scripts
can be found and executed independently.

Layout produced under db/machines/:

    db/
      _common/                         <- shared, run ONCE per database
        01_core_schema_sqlserver.sql
        02_config_schema.sql
        03_ccs_userarchive.sql
        07_report_signoff_columns.sql  (optional)
        run_common.sql                 <- runs the above in order
        README.md
      machines/
        CCS1025/
          01_server.sql
          02_devices_tags_alarms.sql        (native S7)
          02b_devices_tags_alarms_DA.sql     (OPC DA variant — optional)
          03_parameters.sql
          04_batch_mappings.sql
          05_write_failures.sql
          run_all_CCS1025.sql               <- inlines 01..05 for this machine
          README.md
        CCS320/ ...
        CCS720/ ...
      README.md

Source of truth remains the flat generated files (db/schema, db/seed/protocols, db/08...).
Re-run this after regenerating them. Idempotent: rewrites the machines/ + _common trees.
"""
import os, re, shutil

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
DB = os.path.join(REPO, "db")
MACHINES = ["CCS1025", "CCS320", "CCS720"]

SCHEMA = ["01_core_schema_sqlserver.sql", "02_config_schema.sql",
          "03_ccs_userarchive.sql", "07_report_signoff_columns.sql"]


def read(p):
    return open(p, encoding="utf-8").read()


def preamble(text, first_marker_idx):
    """Header comment block before the first machine section."""
    return text[:first_marker_idx].rstrip() + "\n\n"


def split_by_markers(text, marker_re):
    """Return {machine: section_text} splitting on lines matching marker_re (capturing the machine)."""
    lines = text.splitlines(keepends=True)
    idx = []  # (machine, line_start_char)
    pos = 0
    for ln in lines:
        m = marker_re.match(ln)
        if m:
            idx.append((m.group(1), pos))
        pos += len(ln)
    out = {}
    for k, (mach, start) in enumerate(idx):
        end = idx[k + 1][1] if k + 1 < len(idx) else len(text)
        out.setdefault(mach, "")
        out[mach] += text[start:end]
    head = preamble(text, idx[0][1]) if idx else ""
    return head, out


def split_write_failures(text):
    """Group WriteFailureAction INSERT blocks by their Machine value (4th value)."""
    head = text[:text.index("INSERT INTO")].rstrip() + "\n\n"
    out = {m: "" for m in MACHINES}
    for m in re.finditer(r"INSERT INTO WriteFailureAction[^;]*?;", text, re.S):
        block = m.group(0)
        mm = re.search(r"VALUES \([^,]*,[^,]*,[^,]*,\s*'([^']+)'", block)
        if mm and mm.group(1) in out:
            out[mm.group(1)] += block + "\n"
    return head, out


def main():
    common = os.path.join(DB, "_common")
    machines_root = os.path.join(DB, "machines")
    for d in (common, machines_root):
        if os.path.isdir(d):
            shutil.rmtree(d)
        os.makedirs(d)

    # ---- _common: shared schema ----
    run_common = ["-- Run ONCE per database, before any machine folder. All three machines share",
                  "-- one CCS database, so the schema is created here, not per machine.\n"]
    for f in SCHEMA:
        src = os.path.join(DB, "schema", f)
        if os.path.exists(src):
            shutil.copy(src, os.path.join(common, f))
            run_common.append(f"-- === {f} ===")
            run_common.append(read(src))
    open(os.path.join(common, "run_common.sql"), "w", encoding="utf-8").write("\n".join(run_common) + "\n")
    open(os.path.join(common, "README.md"), "w", encoding="utf-8").write(
        "# _common — shared database schema\n\n"
        "All three CCS machines share one database, so create the schema **once** here before\n"
        "loading any machine folder.\n\n"
        "Run either `run_common.sql` (all of the below in order) or the files individually:\n\n"
        "1. `01_core_schema_sqlserver.sql` — master / history / audit / report-template tables\n"
        "2. `02_config_schema.sql` — ConfigUI configuration tables\n"
        "3. `03_ccs_userarchive.sql` — `Batch_Summary`, `DataLog`, `Parameters`, `ParameterMinMax`, `EquipmentSettings`\n"
        "4. `07_report_signoff_columns.sql` — *(optional)* batch sign-off date columns\n")

    # ---- per-machine source splits ----
    servers_head, servers = split_by_markers(
        read(os.path.join(DB, "seed/protocols/00_ccs_servers.sql")),
        re.compile(r"^-- (CCS\d+)\s*$"))
    params_head, params = split_by_markers(
        read(os.path.join(DB, "seed/protocols/04_ccs_parameters.sql")),
        re.compile(r"^-- ==== (CCS\d+):"))
    maps_head, maps = split_by_markers(
        read(os.path.join(DB, "seed/protocols/03_ccs_batch_mappings.sql")),
        re.compile(r"^-- =+ (CCS\d+)\s*$"))
    wf_head, wf = split_write_failures(read(os.path.join(DB, "08_write_failure_actions.sql")))

    for m in MACHINES:
        d = os.path.join(machines_root, m)
        os.makedirs(d)
        # 01 server
        open(os.path.join(d, "01_server.sql"), "w", encoding="utf-8").write(
            f"-- {m} — ServerConfiguration (S7 enabled, DA disabled). ServerId = DeviceMaster.ServerId.\n\n"
            + servers.get(m, f"-- (no server block found for {m})\n"))
        # 02 devices/tags/alarms (S7 primary, DA optional)
        shutil.copy(os.path.join(DB, f"seed/protocols/{m.lower()}_seed_s7.sql"),
                    os.path.join(d, "02_devices_tags_alarms.sql"))
        da = os.path.join(DB, f"seed/protocols/{m.lower()}_seed_da.sql")
        if os.path.exists(da):
            shutil.copy(da, os.path.join(d, "02b_devices_tags_alarms_DA.sql"))
        # 03 parameters
        open(os.path.join(d, "03_parameters.sql"), "w", encoding="utf-8").write(
            f"-- {m} — Parameters + EquipmentSettings key set + ParameterMinMax (from CCS_External_DB.xlsx)\n\n"
            + params.get(m, f"-- (no parameter block for {m})\n"))
        # 04 batch mappings
        open(os.path.join(d, "04_batch_mappings.sql"), "w", encoding="utf-8").write(
            f"-- {m} — TagWriteMapping (DataLog + Batch_Summary) + MappingPostAction handshake\n\n"
            + maps.get(m, f"-- (no batch-mapping block for {m})\n"))
        # 05 write failures
        open(os.path.join(d, "05_write_failures.sql"), "w", encoding="utf-8").write(
            f"-- {m} — WriteFailureAction (database-alert mode) for Batch_Summary + DataLog\n\n"
            + wf.get(m, f"-- (no write-failure rows for {m})\n"))
        # run_all_<M>.sql — inline this machine's 01..05 (run _common first)
        order = ["01_server.sql", "02_devices_tags_alarms.sql", "03_parameters.sql",
                 "04_batch_mappings.sql", "05_write_failures.sql"]
        combined = [f"-- ==========================================================================",
                    f"-- {m}: full machine seed. Run db/_common/run_common.sql ONCE first, then this.",
                    f"-- This inlines 01..05 for {m} so the machine can be provisioned in one step.",
                    f"-- ==========================================================================\n"]
        for f in order:
            combined.append(f"-- ---- {f} ----")
            combined.append(read(os.path.join(d, f)))
        open(os.path.join(d, f"run_all_{m}.sql"), "w", encoding="utf-8").write("\n".join(combined) + "\n")
        # README
        open(os.path.join(d, "README.md"), "w", encoding="utf-8").write(
            f"# {m} — machine SQL\n\n"
            f"Everything needed to provision **{m}** in one CCS database.\n\n"
            f"## Run order\n"
            f"1. **Once per database:** `../../_common/run_common.sql` (shared schema).\n"
            f"2. **This machine:** `run_all_{m}.sql` — or the files individually, in order:\n"
            f"   1. `01_server.sql` — the PLC connection (`ServerConfiguration`).\n"
            f"   2. `02_devices_tags_alarms.sql` — `DeviceMaster` / `DeviceConfiguration` / `TagMaster` / "
            f"`TagConfiguration` / `AlarmConfiguration` (native S7).\n"
            f"      *Use `02b_devices_tags_alarms_DA.sql` instead for an OPC DA site.*\n"
            f"   3. `03_parameters.sql` — `Parameters` / `EquipmentSettings` / `ParameterMinMax`.\n"
            f"   4. `04_batch_mappings.sql` — `TagWriteMapping` / `MappingPostAction`.\n"
            f"   5. `05_write_failures.sql` — `WriteFailureAction`.\n\n"
            f"After loading, set the real PLC IP in `01_server.sql` / `02_devices_tags_alarms.sql` "
            f"(currently the WinCC placeholder `192.100.100.1`).\n")

    # top-level README
    open(os.path.join(machines_root, "README.md"), "w", encoding="utf-8").write(
        "# Machine SQL folders\n\n"
        "One folder per CCS machine, each independently executable.\n\n"
        "## How to provision\n"
        "1. Create the shared schema **once**: run `../_common/run_common.sql`.\n"
        "2. For each machine you are deploying, run its `run_all_<MACHINE>.sql` (or the numbered\n"
        "   files inside the folder in order). Machines are independent — load one, two or all three.\n\n"
        "| Machine | Folder | One-step script |\n"
        "|---|---|---|\n"
        + "".join(f"| {m} | `machines/{m}/` | `run_all_{m}.sql` |\n" for m in MACHINES)
        + "\nEach machine folder has its own README with the detailed order.\n")

    print("Organized SQL into db/_common and db/machines/{CCS1025,CCS320,CCS720}")


if __name__ == "__main__":
    main()
