# Maximus — Complete Software User Manual
## Part 9: Step-by-Step Practical Use Playbooks (Click-by-Click Guide)

---

### Playbook 1: First-Time Admin Setup & Sign-In (`Maximus.ConfigUI`)
1. Open Google Chrome or Microsoft Edge.
2. Type `http://localhost:5000` in the address bar and press **Enter**.
3. If this is the first time opening the software:
   - Enter **Username** (e.g. `admin`), **Full Name**, **Password**, and **Confirm Password**.
   - Click **Create Admin**.
4. On the **Login** screen, type your **Username** and **Password**.
5. Click **Sign In**.
6. **Verify:** The **Dashboard** opens and your username + role appear at the top right.

---

### Playbook 2: Connect a PLC or Energy Gateway (`Protocol & Servers`)
1. Click **Protocol & Servers** in the top navigation bar.
2. Click **Add Server**.
3. Select the **Protocol** (for example: `S7`, `Ua`, `ModbusTcp`, or `ModbusRtu`).
4. Enter a short **ServerId** (e.g. `PLC_Line1`) and **Name** (e.g. `Main Blender S7-1500`).
5. Enter the **EndpointUrl**:
   - Siemens S7: `s7://192.168.1.10?rack=0&slot=2`
   - OPC UA: `opc.tcp://192.168.1.20:4840`
   - RS-485 Gateway: `rtutcp://192.168.1.50:502?wordOrder=cdab`
6. Check **Enabled**.
7. Click **Test Connection** to verify reachability, then click **Save**.
8. **Verify:** The new server appears in the list with an **Enabled** badge.

---

### Playbook 3: Import WinCC Tags & Connections (`.txt` / `.xlsx`)
1. In WinCC Explorer, export your tags/connections to a `.txt` or `.xlsx` file.
2. In `Maximus.ConfigUI`, click **Tags** in the top bar.
3. Click **Import WinCC TXT/XLSX**.
4. Click **Choose File**, select your `.txt` or `.xlsx` file, and click **Preview**.
5. Review the detected connections and tags; uncheck any test tags you do not need.
6. Click **Commit Selected Tags**.
7. **Verify:** You are returned to **Tags** and the imported `TagKey` and `NodeId` rows are listed.

---

### Playbook 4: Check Live Values & Connection Health (`Live Monitor`)
1. Click **Live Monitor** in the top bar.
2. Confirm the top-right badge reads **`● Live SSE Stream`** (green).
3. Under **Device / PLC Live Status**, verify your server shows **`Online`** (green).
4. Press **`/`** on your keyboard (or click the search box) and type a tag name (e.g. `Temp`).
5. **Verify:** The live **Value**, **Quality** (`Good`), and **Timestamp** update automatically every 1.5 seconds.
6. Scroll down to **Mapping Trigger Diagnostics** to see each `RowGroup`'s `Last Decision` (`fired`, `condition-false`, `dwell-waiting`, etc.).

---

### Playbook 5: Create a Complete Batch Mapping + Post Action + Dry-Run (`Batch Mapping Wizard`)
1. Click **Data Mapping** -> **Batch Mapping Wizard**.
2. *(Optional)* To edit an existing group, select it in **Load Existing RowGroup** and click **Load Group**.
3. **Step 1 (Left Panel):** Check the boxes next to the source tags you want to save (e.g., `BatchID`, `Temp`, `Speed`).
4. **Step 2 (Right Panel):**
   - Pick **Target Table** (e.g., `Batch_Data_Prod`).
   - Set **Operation** = `Insert` and **RowGroup** = `CycleLog`.
   - Set **Trigger** = `OnTrigger` (or `OnInterval`).
   - If `OnTrigger`: select **Trigger Tag** (e.g., `PLC.BatchEndBit`), **Edge Mode** = `Rising`, and check **Suppress Startup Edge**.
   - *(Optional)* Click **+ Add Condition** under **Multi-Condition Gate Rules** (e.g. `PLC.MachineState == 2`).
5. **Step 3 (Bottom Grid):**
   - Click **Auto-Match Columns** (or select each **Target Column** manually).
   - Click **`+ Add Constant`** to add fixed text (e.g., `Checked_By = Pending`) and **`+ Add Now`** for `LoggedAt`.
   - To convert milliseconds to seconds, type `0.001` in **SCALE** (`0.000016666667` for minutes).
6. **Step 4 (Post Actions):**
   - Click **`+ Reset Trigger Tag (0)`** so CCS automatically writes `0` back to the PLC trigger bit after SQL saves the row.
7. Click **Dry-Run / SQL Preview** to inspect the generated SQL and live values safely.
8. Click **Save All Mappings to Database**.
9. **Verify:** A green success message confirms all mappings and post actions were saved.

---

### Playbook 6: Set Up Unlimited Energy Meters & Shift Analytics (`Energy EMS`)
1. Ensure `"EnableEnergyManagement": true` is set in `appsettings.json` for `Maximus.Worker` and `Maximus.ConfigUI`.
2. Click **Energy EMS** in the top bar.
3. **Tab 1 — Meter Master:** Add meters individually or upload your CSV (`MeterCode`, `ActualMeterName`, `CapacityKw`, `ConverterIp`, `SlaveId`, `TargetTable`).
4. **Tab 2 — Shift & Tariff Master:** Add each shift (`ShiftCode`, `ShiftName`, `StartTime`, `EndTime`, `Tariff Rate/kWh`, `CO2 kg/kWh`).
5. **Tab 3 — Dynamic Parameter Profile & Table Builder:**
   - Click **Standard 3-Phase (10)** (or **Minimal Billing (4)** / **Advanced + Harmonics (17)**).
   - Check/uncheck **Read**, **Log Table**, or **Daily Summary** (`Start + End (kWh)` for `Total_kWh`, `Avg` for `PowerFactor` and `ActivePower_kW`).
   - Select the **Meter Source Protocol** (`ModbusRtu`, `ModbusTcp`, `S7`, `Ua`, or `Da`).
   - Click **Auto-Provision Gateways, Tags, Mappings & Create Tables**.
6. Click **Day-Wise & Shift-Wise Analytics ->**, filter by **From Date**, **To Date**, **Shift**, or **Department**, and click **Export CSV / Excel**.

---

### Playbook 7: View, Sign Off, Hide/Show Tabs & Export Reports (`Maximus.Reporting.WinCC`)
1. Open the **Reports** screen inside WinCC Explorer (or `Maximus.Reporting.Desktop`).
2. On the **Batch Reports** tab, choose **From Date** / **To Date** and click a batch row.
3. Click **Preview** — verify the Cover Page and Repeating Page Header (including **Machine Serial No**).
4. Click **Sign Off**, enter your username, password, and signature meaning, then click **OK** (removes `DRAFT` watermark).
5. Click **Export** to save PDF or Excel.
6. **To Hide/Show Batch, Alarm, or Audit Tabs or Change Machine Serial Number:**
   - Click **Designer & Settings -> Configuration Settings**, enter the Designer password.
   - On **Machine Details**, update **Serial Number**.
   - On **Report Layout & Sections -> Report Tabs Visibility ([UI])**, check/uncheck **Show Batch Report Tab**, **Show Alarm Report Tab**, **Show Audit Report Tab**, and **Save**.

---

### Playbook 8: Clone Configuration to Another PC (`Snapshot`)
1. On the source PC, click **Snapshot** -> **Download Snapshot (.json)**.
2. On the destination PC, open **Snapshot**, choose the `.json` file, and click **Import Snapshot**.
3. **Verify:** Green banner confirms how many servers, tags, mappings, and masters were imported.

---

### Playbook 9: Use Universal Web / Desktop Reporting & Import a Customer Format (`Maximus.Reporting.Web` / `Universal.Desktop`)
1. Open **`Maximus.Reporting.Web`** in your browser (or launch **`Maximus.Reporting.Universal.Desktop`**).
2. To build a layout automatically from a customer sample:
   - Go to **Import Sample** (`/Studio/ImportSample`) in Web, or click **Import Excel/PDF/JPG** in the Desktop Ribbon.
   - Upload a `.xlsx`, `.pdf`, or `.jpg`/`.png` file, choose your target DataSource & Table, and generate a draft `.repx` template.
3. Open **Reports** (`/Reports`), pick your report (e.g., `BATCH_BMR`), filter rows, click **Preview**, and **Export PDF/Excel** (SHA-256 integrity hash is returned in `X-Report-Sha256`).
4. To deploy validated configs/templates to another plant workstation, click **Studio -> Export `.maxpkg`** (all connection-string passwords are automatically masked).

---

### Playbook 10: Run Tasks with the Autonomous AI Assistant (`ConfigUI`, `Reporting.Web`, `Universal.Desktop`)
1. Open the assistant in your active app:
   - **`Maximus.ConfigUI`:** Sign in -> click **AI Assistant** at top right.
   - **`Maximus.Reporting.Web`:** Open **AI & Predictive (`/Insights`)** or click **AI Agent** at top right.
   - **`Maximus.Reporting.Universal.Desktop`:** Ribbon -> **AI Assistant** -> **Open AI Chat**.
2. Click **Authorized Tools** / **View Authorized Tools** to see which actions your signed-in role permits.
3. Type a read/analysis request such as:
   - `"list configured servers"` (`ConfigUI`), or `"diagnose write failures"` (`ConfigUI`)
   - `"find 'cleaning' reports"` (`Web`/`Desktop`), or `"calculate oee plannedMinutes=480 downtimeMinutes=30 idealCycleTimeSeconds=6 totalCount=4200 goodCount=4095"`
4. When requesting a change (for example `"toggle tag enabled tagKey=BLENDER_SPEED enabled=false"` or `"add logbook entry ..."`), review the **Confirm** banner/dialog carefully and click **Confirm & Execute** (or **Cancel** to abort).
5. Expand **Execution Details** to inspect every tool executed, authorization status, and actual returned result.
