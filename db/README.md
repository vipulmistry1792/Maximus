# CCS.DataService — database SQL

Organised so each machine's scripts are self-contained and can be run independently.

```
db/
  shared/                 run ONCE — schema shared by all machines
  machines/
    CCS1025/  CCS320/  CCS720/   one folder per machine (server, tags, params, mappings, alerts)
```

## To bring up the whole plant
1. Run everything in `shared/` once (order in `shared/README.md`).
2. For each machine, run its folder under `machines/<MACHINE>/` (steps `01`→`05`, or the single `<MACHINE>_complete_s7.sql`).

## To add one machine
Run `shared/` if not already applied, then just that machine's folder. Nothing else is touched.

## For Non-Fitzpatrick Roller Compactor Machines (Blank Database)
If your target machine is **NOT** a Fitzpatrick Roller Compactor (e.g. Tablet Press, Fluid Bed Dryer, Bin Blender, Coater, Autoclave, or custom PLC machine):

1. **Run the Turnkey Blank Database Script**:
   ```powershell
   sqlcmd -S <SqlServer> -i "db\Blank_Database_Setup.sql"
   ```
   *This provisions the 28 core Clean Architecture, configuration, and dynamic reporting tables with ZERO Fitzpatrick roller compactor tags or hardware mappings.*
2. **Configure `CCS.ConfigUI`**:
   In `src/CCS.ConfigUI/appsettings.json`, ensure `"RequireProvisionedDatabase": false` during initial onboarding so the management UI connects and allows you to configure tags, OPC servers, and mappings from the web dashboard.
3. **Dynamic Table Creation**:
   Once you define tags and write mappings in `ConfigUI`, `TargetTableProvisioner` automatically generates any required process/batch logging tables on runtime service startup.

