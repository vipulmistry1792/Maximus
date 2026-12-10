#!/usr/bin/env python3
"""
Organises the generated SQL into a machine-wise tree so each machine's scripts live together and
can be run independently:

    db/
      shared/                         # run ONCE for the whole database (all machines)
        01_core_schema_sqlserver.sql
        02_config_schema.sql
        03_ccs_userarchive.sql
        07_report_signoff_columns.sql (optional)
        README.md
      machines/
        CCS1025/  CCS320/  CCS720/
          01_server.sql               # ServerConfiguration (S7 + DA) for this machine
          02_devices_tags_alarms_s7.sql
          02_devices_tags_alarms_da.sql
          03_parameters.sql           # Parameters + ParameterMinMax + EquipmentSettings
          04_batch_mappings.sql       # TagWriteMapping + MappingPostAction
          05_write_failure_actions.sql
          CCS<machine>_complete_s7.sql # the five S7 files concatenated in order — one-shot
          README.md
      README.md

Run order for one machine (also in each folder's README):
    shared/*  (once, database-wide)  ->  machines/<M>/01..05  (or the _complete_s7.sql one-shot)

Reproduce: run the three generators, then this organizer:
    python tools/generate_seed.py && python tools/generate_userarchive.py \
      && python tools/generate_batch_mappings.py && python tools/generate_sql_tree.py
"""
import os, re, shutil

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
DB = os.path.join(REPO, "db")
FLAT = os.path.join(DB, "seed", "protocols")
SCHEMA = os.path.join(DB, "schema")
MACHINES = ["CCS1025", "CCS320", "CCS720"]


def read(p):
    return open(p, encoding="utf-8").read()


def write(p, text):
    os.makedirs(os.path.dirname(p), exist_ok=True)
    open(p, "w", encoding="utf-8").write(text if text.endswith("\n") else text + "\n")


def split_by_markers(text, markers):
    """markers: ordered list of (machine, line_predicate). Returns {machine: block_text}."""
    lines = text.splitlines()
    idxs = []
    for i, ln in enumerate(lines):
        for m, pred in markers:
            if pred(ln):
                idxs.append((i, m))
    idxs.append((len(lines), None))
    out = {}
    for k in range(len(idxs) - 1):
        start, m = idxs[k]
        end = idxs[k + 1][0]
        out[m] = "\n".join(lines[start:end]).strip()
    return out


def machine_servers():
    txt = read(os.path.join(FLAT, "00_ccs_servers.sql"))
    hdr = "\n".join(l for l in txt.splitlines() if l.startswith("--") and "CCS." in l)
    blocks = split_by_markers(txt, [(m, (lambda ln, mm=m: ln.strip() == f"-- {mm}")) for m in MACHINES])
    return {m: blocks.get(m, "") for m in MACHINES}


def machine_parameters():
    txt = read(os.path.join(FLAT, "04_ccs_parameters.sql"))
    return split_by_markers(txt, [(m, (lambda ln, mm=m: ln.startswith(f"-- ==== {mm}:"))) for m in MACHINES])


def machine_mappings():
    txt = read(os.path.join(FLAT, "03_ccs_batch_mappings.sql"))
    return split_by_markers(txt, [(m, (lambda ln, mm=m: ln.startswith("-- ====") and ln.rstrip().endswith(mm))) for m in MACHINES])


def machine_write_failures():
    txt = read(os.path.join(DB, "08_write_failure_actions.sql"))
    # Split the file into INSERT blocks, assign each to the machine named in its VALUES.
    blocks = re.split(r"(?=INSERT INTO WriteFailureAction)", txt)
    out = {m: [] for m in MACHINES}
    for b in blocks:
        for m in MACHINES:
            if f"'{m} " in b or f"'{m}'" in b:
                out[m].append(b.strip())
                break
    return {m: "\n\n".join(v) for m, v in out.items()}


HEADER = "-- CCS.DataService — {machine} — {what}\n-- Part of the machine-wise SQL tree. See this folder's README.md for run order.\n\n"


def main():
    shared_dir = os.path.join(DB, "shared")
    machines_dir = os.path.join(DB, "machines")
    # Clean previous tree output (idempotent).
    for d in (shared_dir, machines_dir):
        if os.path.isdir(d):
            shutil.rmtree(d)

    # ---- shared schema ----
    os.makedirs(shared_dir, exist_ok=True)
    for f in ["01_core_schema_sqlserver.sql", "02_config_schema.sql",
              "03_ccs_userarchive.sql", "07_report_signoff_columns.sql"]:
        src = os.path.join(SCHEMA, f)
        if os.path.exists(src):
            shutil.copy(src, os.path.join(shared_dir, f))
    write(os.path.join(shared_dir, "README.md"),
          "# Shared schema (run once for the whole database)\n\n"
          "Run these **once**, in order, before any machine folder — they create every table all\n"
          "machines share:\n\n"
          "1. `01_core_schema_sqlserver.sql` — master / history / audit / report-template tables\n"
          "2. `02_config_schema.sql` — ConfigUI configuration tables\n"
          "3. `03_ccs_userarchive.sql` — Batch_Summary, DataLog, Parameters, ParameterMinMax, EquipmentSettings\n"
          "4. `07_report_signoff_columns.sql` — *optional* batch sign-off date columns\n\n"
          "Then run each machine's folder under `../machines/<MACHINE>/`.\n")

    servers = machine_servers()
    params = machine_parameters()
    mappings = machine_mappings()
    wfa = machine_write_failures()

    for m in MACHINES:
        d = os.path.join(machines_dir, m)
        os.makedirs(d, exist_ok=True)
        f01 = HEADER.format(machine=m, what="server connection (ServerConfiguration)") + (servers.get(m) or "")
        f02s = read(os.path.join(FLAT, f"{m.lower()}_seed_s7.sql"))
        f02d = read(os.path.join(FLAT, f"{m.lower()}_seed_da.sql"))
        f03 = HEADER.format(machine=m, what="parameters / min-max / equipment settings") + (params.get(m) or "")
        f04 = HEADER.format(machine=m, what="batch write mappings + post-actions") + (mappings.get(m) or "")
        f05 = HEADER.format(machine=m, what="write-failure actions") + (wfa.get(m) or "")
        write(os.path.join(d, "01_server.sql"), f01)
        write(os.path.join(d, "02_devices_tags_alarms_s7.sql"), f02s)
        write(os.path.join(d, "02_devices_tags_alarms_da.sql"), f02d)
        write(os.path.join(d, "03_parameters.sql"), f03)
        write(os.path.join(d, "04_batch_mappings.sql"), f04)
        write(os.path.join(d, "05_write_failure_actions.sql"), f05)

        complete = (
            f"-- CCS.DataService — {m} — COMPLETE S7 setup (one-shot)\n"
            f"-- Run AFTER ../../shared/*. Equivalent to running 01,02(s7),03,04,05 in order.\n\n"
            + "\n\nGO\n\n".join([f01, f02s, f03, f04, f05]) + "\n")
        write(os.path.join(d, f"{m}_complete_s7.sql"), complete)

        write(os.path.join(d, "README.md"),
              f"# {m} — SQL setup\n\n"
              f"Run **after** the shared schema in `../../shared/`. Order:\n\n"
              f"1. `01_server.sql` — the PLC connection (S7 enabled, DA disabled)\n"
              f"2. `02_devices_tags_alarms_s7.sql` — device, tags and alarms (native S7)\n"
              f"   *(use `02_devices_tags_alarms_da.sql` instead for an OPC-DA site)*\n"
              f"3. `03_parameters.sql` — recipe parameters, min/max, equipment-settings keys\n"
              f"4. `04_batch_mappings.sql` — batch write pipeline (DataLog + Batch_Summary)\n"
              f"5. `05_write_failure_actions.sql` — write-failure alerting\n\n"
              f"Or run everything for {m} at once with **`{m}_complete_s7.sql`**.\n\n"
              f"Set the real PLC IP in `01_server.sql` and `02_devices_tags_alarms_*.sql` before go-live.\n")

    write(os.path.join(DB, "README.md"),
          "# CCS.DataService — database SQL\n\n"
          "Organised so each machine's scripts are self-contained and can be run independently.\n\n"
          "```\n"
          "db/\n"
          "  shared/                 run ONCE — schema shared by all machines\n"
          "  machines/\n"
          "    CCS1025/  CCS320/  CCS720/   one folder per machine (server, tags, params, mappings, alerts)\n"
          "```\n\n"
          "## To bring up the whole plant\n"
          "1. Run everything in `shared/` once (order in `shared/README.md`).\n"
          "2. For each machine, run its folder under `machines/<MACHINE>/` "
          "(steps `01`→`05`, or the single `<MACHINE>_complete_s7.sql`).\n\n"
          "## To add one machine\n"
          "Run `shared/` if not already applied, then just that machine's folder. Nothing else is touched.\n\n"
          "Regenerate this tree with `python tools/generate_sql_tree.py` after re-running the three\n"
          "`generate_*.py` seed generators.\n")

    # Retire the flat layout now that the tree is authoritative.
    shutil.rmtree(FLAT, ignore_errors=True)
    seed_dir = os.path.join(DB, "seed")
    if os.path.isdir(seed_dir) and not os.listdir(seed_dir):
        os.rmdir(seed_dir)
    for f in ["08_write_failure_actions.sql"]:
        p = os.path.join(DB, f)
        if os.path.exists(p):
            os.remove(p)
    if os.path.isdir(SCHEMA):
        shutil.rmtree(SCHEMA)  # moved into shared/

    print("Built machine-wise SQL tree under db/shared and db/machines.")


if __name__ == "__main__":
    main()
