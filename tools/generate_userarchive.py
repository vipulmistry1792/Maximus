#!/usr/bin/env python3
"""
Creates and seeds the WinCC-UserArchive-equivalent tables for CCS:

  Batch_Summary     batch header (WinCC UA#Batch_Summary shape) — written by mappings
  DataLog           per-interval process log (WinCC UA#DataLog shape) — written by mappings
  Parameters        recipe parameter dictionary (from CCS_External_DB.xlsx) — reference seed
  ParameterMinMax   min/max limit pairs derived from the dictionary — reference seed
  EquipmentSettings EAV of current parameter values per machine — structure seeded here

DDL  -> db/schema/03_ccs_userarchive.sql
Seed -> db/seed/protocols/04_ccs_parameters.sql   (Parameters + ParameterMinMax + EquipmentSettings)

Batch_Summary / DataLog are WRITTEN by TagWriteMapping (see 03_ccs_batch_mappings.sql). They are
created here (not runtime-provisioned) because their column set is fixed by the WinCC record.
Parameters / ParameterMinMax are static reference data. EquipmentSettings is seeded with one row
per (machine, parameter) with a NULL value; live value capture is a code-side batch-start snapshot
(the tag-keyed mapping model cannot upsert on a constant EAV key), noted in the file header.
"""
import os, re
try:
    import openpyxl
except ImportError:
    raise SystemExit("openpyxl required: pip install openpyxl --break-system-packages")

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
SRC = os.environ.get("CCS_WINCC_SRC", os.path.join(REPO, "wincc-source"))
SCHEMA_OUT = os.path.join(REPO, "db", "schema")
SEED_OUT = os.environ.get("CCS_SEED_OUT", os.path.join(REPO, "db", "seed", "protocols"))
NOW = "2026-07-27T00:00:00+00:00"
BY = "seed-gen"
SHEET_MACHINE = {"Fitz_CCS320": "CCS320", "Fitz_CCS720": "CCS720", "Fitz_CCS1025": "CCS1025"}


def q(s):
    return "NULL" if s is None or s == "" else "'" + str(s).replace("'", "''") + "'"


def load_params():
    wb = openpyxl.load_workbook(os.path.join(SRC, "CCS_External_DB.xlsx"), data_only=True)
    out = {}
    for ws in wb.worksheets:
        m = SHEET_MACHINE[ws.title]
        rows = []
        for r in ws.iter_rows(min_row=4, values_only=True):
            if r and r[0] not in (None, ""):
                pid = int(str(r[0]).strip())
                name = str(r[1]).strip() if r[1] else ""
                unit = None if r[2] in (None, "NULL", "") else str(r[2]).strip()
                desc = None if r[3] in (None, "NULL", "") else str(r[3]).strip()
                rows.append((pid, name, unit, desc))
        out[m] = rows
    return out


# ---------------------------------------------------------------- DDL
def ddl():
    T = []
    T.append("/* ============================================================================")
    T.append("   CCS.DataService — WinCC UserArchive-equivalent tables (SQL Server, idempotent)")
    T.append("   Batch_Summary + DataLog (written by mappings), Parameters + ParameterMinMax")
    T.append("   (reference), EquipmentSettings (EAV). Run after 01/02 core+config schema.")
    T.append("   ============================================================================ */")
    T.append("SET XACT_ABORT ON;\nGO\n")

    def table(name, cols, pk="Id", extra_idx=None, identity=True):
        s = [f"IF OBJECT_ID(N'[dbo].[{name}]', N'U') IS NULL", "BEGIN",
             f"    CREATE TABLE [dbo].[{name}] ("]
        body = []
        if identity:
            body.append("    [Id] BIGINT NOT NULL IDENTITY(1,1)")
        for c, ty, null in cols:
            body.append(f"    [{c}] {ty} {'NULL' if null else 'NOT NULL'}")
        body.append(f"    CONSTRAINT [PK_{name}] PRIMARY KEY ([Id])")
        s.append(",\n".join(body))
        s.append("    );")
        s.append("END;\nGO")
        if extra_idx:
            for ixname, ixcols, uniq in extra_idx:
                cl = ", ".join(f"[{c}]" for c in ixcols)
                u = "UNIQUE " if uniq else ""
                s.append(f"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'{ixname}' AND object_id=OBJECT_ID(N'[dbo].[{name}]'))")
                s.append(f"    CREATE {u}INDEX [{ixname}] ON [dbo].[{name}] ({cl});")
                s.append("GO")
        return "\n".join(s) + "\n"

    NV = lambda n: f"NVARCHAR({n})"
    # Batch_Summary (WinCC UA#Batch_Summary union, normalised)
    T.append(table("Batch_Summary", [
        ("Machine", NV(16), False), ("Receipe_Name", NV(100), True), ("Batch_ID", NV(50), False),
        ("Batch_Number", NV(50), True), ("Product_Name", NV(100), True),
        ("B_Start_Sec_Name", NV(50), True), ("B_End_Sec_Name", NV(50), True),
        ("Batch_Start", NV(70), True), ("Batch_End", NV(70), True), ("Batch_Total_Time", NV(50), True),
        ("BMR_No", NV(50), True), ("Area", NV(50), True), ("Batch_Size", NV(50), True), ("LotNo", NV(70), True),
        ("Checked_By", NV(70), True), ("Approved_By", NV(70), True),
        ("Checked_By_Date", NV(70), True), ("Approved_By_Date", NV(70), True),
        ("Fingerprint", NV(64), True),
        ("CreatedAtUtc", "DATETIMEOFFSET", True), ("CreatedBy", NV(64), True),
    ], extra_idx=[("IX_Batch_Summary_Machine_BatchId", ["Machine", "Batch_ID"], True)]))

    # DataLog (WinCC UA#DataLog union, normalised)
    proc = ["HFS_CURRENT", "VFS_CURRENT", "IFS_CURRENT", "SB_CURRENT", "ROLLS_CURRENT", "MILL_CURENT",
            "HFS_SPEED", "VFS_SPEED", "IFS_SPEED", "SB_SPEED", "ROLLS_SPEED", "MILL_SPEED",
            "ROLLS_PRESSURE", "ROLLS_FORCE", "ROLLS_GAP"]
    dl = [("Machine", NV(16), True), ("Batch_Name", NV(50), False), ("Date_DT", NV(20), True),
          ("Time_TM", NV(20), True), ("SampleTimeUtc", "DATETIMEOFFSET", True)]
    dl += [(c, "FLOAT", True) for c in proc]
    dl += [("CreatedAtUtc", "DATETIMEOFFSET", True), ("CreatedBy", NV(64), True)]
    T.append(table("DataLog", dl,
             extra_idx=[("IX_DataLog_Batch_Time", ["Batch_Name", "SampleTimeUtc"], False)]))

    # Parameters (reference dictionary)
    T.append(table("Parameters", [
        ("Machine", NV(16), False), ("ParameterId", "INT", False), ("ParameterName", NV(200), False),
        ("Unit", NV(32), True), ("Description", NV(400), True),
        ("CreatedAtUtc", "DATETIMEOFFSET", False), ("CreatedBy", NV(64), True),
    ], extra_idx=[("IX_Parameters_Machine_ParameterId", ["Machine", "ParameterId"], True),
                  ("IX_Parameters_Machine_Name", ["Machine", "ParameterName"], True)]))

    # ParameterMinMax
    T.append(table("ParameterMinMax", [
        ("Machine", NV(16), False), ("Variable", NV(200), False),
        ("SetpointParameterName", NV(200), True), ("MinParameterName", NV(200), True),
        ("MaxParameterName", NV(200), True), ("Unit", NV(32), True),
        ("MinValue", "FLOAT", True), ("MaxValue", "FLOAT", True),
        ("CreatedAtUtc", "DATETIMEOFFSET", False), ("CreatedBy", NV(64), True),
    ], extra_idx=[("IX_ParameterMinMax_Machine_Variable", ["Machine", "Variable"], True)]))

    # EquipmentSettings — exact WinCC UA shape. One row per (BatchName, ParameterID, ValueType):
    # ValueType 'Start_Value.' rows written on EX_SV, 'End_Value.' rows on EX_EV. ParameterID is the
    # Parameters.ParameterId for the tag. This is the report's Recipe-Parameters Start/End source.
    T.append(table("EquipmentSettings", [
        ("DateAndTime", "DATETIMEOFFSET", True), ("BatchName", NV(128), False),
        ("Machine", NV(16), True), ("ParameterID", "INT", False),
        ("Value", NV(100), True), ("ValueType", NV(20), False),
        ("CreatedAtUtc", "DATETIMEOFFSET", True), ("CreatedBy", NV(64), True),
    ], extra_idx=[("IX_EquipmentSettings_Batch_Param_Type", ["BatchName", "ParameterID", "ValueType"], True),
                  ("IX_EquipmentSettings_BatchName", ["BatchName"], False)]))

    open(os.path.join(SCHEMA_OUT, "03_ccs_userarchive.sql"), "w").write("\n".join(T) + "\n")
    print("wrote db/schema/03_ccs_userarchive.sql (5 tables)")


# ---------------------------------------------------------------- seed
def pair_minmax(params):
    """Return list of (variable, setpoint_name|None, min_name|None, max_name|None, unit)."""
    by_name = {n: (pid, u, d) for pid, n, u, d in params}
    groups = {}
    for pid, n, u, d in params:
        m = re.search(r"^(.*?)_(Minimum|Maximum)_(.*)$", n)
        if not m:
            continue
        base = f"{m.group(1)}_{m.group(3)}"          # e.g. HFS_Speed_Setpoint_(RPM)
        g = groups.setdefault(base, {"unit": u})
        g["min" if m.group(2) == "Minimum" else "max"] = n
        if u:
            g["unit"] = u
    out = []
    for base, g in groups.items():
        sp = base if base in by_name else None       # the plain setpoint parameter, if present
        out.append((base, sp, g.get("min"), g.get("max"), g.get("unit")))
    return out


def seed(all_params):
    S = []
    S.append("-- CCS.DataService — Parameters + ParameterMinMax seed")
    S.append("-- Auto-generated by tools/generate_userarchive.py from CCS_External_DB.xlsx.")
    S.append("-- Prerequisite: db/schema/03_ccs_userarchive.sql applied.")
    S.append("-- EquipmentSettings is NOT seeded: it is written per batch at runtime by")
    S.append("-- BatchParameterSnapshotSink (StartValue at batch start, EndValue at batch end).\n")
    pcols = "Machine, ParameterId, ParameterName, Unit, Description, CreatedAtUtc, CreatedBy"
    mcols = "Machine, Variable, SetpointParameterName, MinParameterName, MaxParameterName, Unit, CreatedAtUtc, CreatedBy"
    for m, params in all_params.items():
        S.append(f"-- ==== {m}: {len(params)} parameters ====")
        for pid, name, unit, desc in params:
            S.append(f"INSERT INTO Parameters ({pcols}) VALUES "
                     f"({q(m)}, {pid}, {q(name)}, {q(unit)}, {q(desc)}, {q(NOW)}, {q(BY)});")
        pairs = pair_minmax(params)
        S.append(f"-- ParameterMinMax for {m}: {len(pairs)} min/max pairs")
        for var, sp, mn, mx, unit in pairs:
            S.append(f"INSERT INTO ParameterMinMax ({mcols}) VALUES "
                     f"({q(m)}, {q(var)}, {q(sp)}, {q(mn)}, {q(mx)}, {q(unit)}, {q(NOW)}, {q(BY)});")
        S.append("")
    open(os.path.join(SEED_OUT, "04_ccs_parameters.sql"), "w").write("\n".join(S) + "\n")
    tot = sum(len(p) for p in all_params.values())
    pm = sum(len(pair_minmax(p)) for p in all_params.values())
    print(f"wrote db/seed/protocols/04_ccs_parameters.sql "
          f"(Parameters={tot}, ParameterMinMax={pm}; EquipmentSettings written at runtime)")


def main():
    os.makedirs(SCHEMA_OUT, exist_ok=True)
    os.makedirs(SEED_OUT, exist_ok=True)
    ddl()
    seed(load_params())


if __name__ == "__main__":
    main()
