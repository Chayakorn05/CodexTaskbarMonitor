# Codex Taskbar Monitor

Windows Taskbar widget (C# / WPF / .NET 10) สำหรับแสดงโควตาคงเหลือ (%) แบบ **5 ชั่วโมง** และ **7 วัน** ของ **Claude**, **Codex** และ **Antigravity** แบบเรียลไทม์บน Taskbar พร้อม System Tray, หน้าต่างรายละเอียด (Details) และหน้าต่างตั้งค่า (Settings)

---

## ความสามารถหลัก

- **Taskbar Widget** — แสดงโควตาคงเหลือของ Codex, Claude และ Antigravity บน Taskbar พร้อมสีตามระดับคงเหลือ (`> 50%` เขียว, `21–50%` ทอง, `<= 20%` แดงส้ม)
- **เลือกแสดง/ซ่อนได้ทีละตัว** — ซิงก์สถานะตรงกันทั้งเมนูคลิกขวาบน Widget, เมนู System Tray และหน้า Details (ต้องเปิดไว้อย่างน้อย 1 ตัว)
- **หน้า Details** — แสดง ProgressBar, เวลารีเซ็ต (เวลาท้องถิ่น) พร้อมนับถอยหลังแบบเรียลไทม์, สถานะ `Connected / Partial / Offline / Refreshing`, ข้อความแจ้งเตือนเมื่อโควตาเหลือน้อย (`<= 20%`) หรือหมด (`0%`) และปรับขนาดหน้าต่างได้
- **หน้า Settings** — ปรับความถี่การอัปเดต (`1 / 2 / 5 / 10 นาที`), ปรับความโปร่งใสของ Widget (`30%–100%`) แบบเห็นผลทันที, แจ้งเตือนผ่าน Windows Notification เมื่อโควตาต่ำกว่า `10%` และตั้งค่าเปิดอัตโนมัติพร้อม Windows
- **ปลอดภัยและไม่รบกวน** — ทำงานแบบ Single Instance, ไม่แก้ไขหรือ hook `explorer.exe`, คืน focus ให้แอปเดิมหลังปิดเมนู/หน้าต่าง และอ่าน OAuth token ของ Claude แบบ read-only เท่านั้น

---

## ข้อกำหนดเบื้องต้น

- **OS:** Windows 10 / Windows 11 (64-bit)
- **Claude:** ติดตั้ง Claude Code และล็อกอินด้วยบัญชี **Pro / Max** (อ่าน token จาก `%USERPROFILE%\.claude\.credentials.json` หรือ `$CLAUDE_CONFIG_DIR`)
- **Codex (ไม่บังคับ):** ติดตั้ง `codex` CLI และล็อกอินด้วยบัญชีแผนที่มีโควตารอบ 5 ชั่วโมง / 7 วัน (Plus / Pro)
- **Antigravity (ไม่บังคับ):** ติดตั้ง Antigravity CLI (`winget install --id Google.AntigravityCLI`) และล็อกอินไว้ก่อน

---

## การติดตั้ง (Install)

1. คัดลอกไฟล์จากโฟลเดอร์ `publish\` (`CodexTaskbarMonitor.exe` และโฟลเดอร์ `Assets\`) ไปไว้ในโฟลเดอร์ที่ต้องการ เช่น:
   ```text
   %LOCALAPPDATA%\Programs\CodexTaskbarMonitor\
   ```
   *(หมายเหตุ: แม้ไม่ได้คัดลอกโฟลเดอร์ `Assets\` ไปด้วย โปรแกรมยังคงดึงไอคอนจากตัว `.exe` หรือใช้ไอคอนระบบแทนได้โดยไม่พัง)*
2. ดับเบิลคลิก `CodexTaskbarMonitor.exe` เพื่อเริ่มใช้งาน
3. *(ทางเลือก)* เปิดให้รันอัตโนมัติทุกครั้งที่เปิดเครื่อง: คลิกขวาที่ Widget หรือไอคอนใน System Tray → **Settings** → ติ๊ก **เปิดโปรแกรมอัตโนมัติพร้อม Windows**

---

## การใช้งาน (Use)

| การกระทำ | ผลลัพธ์ |
| :--- | :--- |
| **คลิกซ้ายที่ Widget** | เปิดหน้าต่าง **Details** (หรือดึงกลับมาหากพับไว้) |
| **คลิกขวาที่ Widget / ไอคอน Tray** | เปิดเมนู `Refresh Usage`, `Open Details`, `Settings`, `Show Codex`, `Show Claude`, `Show Antigravity`, `Hide/Show Widget`, `Exit` |
| **ดับเบิลคลิกไอคอน Tray** | ซ่อน / แสดง Widget บน Taskbar |
| **เอาเมาส์ชี้แถวที่ขึ้น `--%`** | ดูสาเหตุที่ดึงข้อมูลไม่ได้ผ่าน Tooltip |
| **คลิก Windows Notification โควตา `< 10%`** | เปิดหน้าต่าง **Details** ทันที |

### หมายเหตุเรื่อง Claude Token
- OAuth token ใน `.credentials.json` มีอายุประมาณ **8 ชั่วโมง**
- โปรแกรมนี้จะ **ไม่เขียนทับไฟล์ `.credentials.json` เอง** เพื่อป้องกันปัญหาล็อกเอาต์
- เมื่อ token หมดอายุ โปรแกรมจะเรียก Claude Code CLI (`claude --safe-mode --no-session-persistence --effort low -p "hi"`) ให้อัตโนมัติเพื่อให้ตัว Claude CLI เป็นผู้รีเฟรช token แทน (จำกัดไม่เกิน 1 ครั้งต่อ 15 นาทีกรณีล้มเหลว และกำหนดตำแหน่ง CLI เองได้ด้วย `CLAUDE_CLI_PATH`)
- หากรีเฟรชอัตโนมัติไม่สำเร็จ สามารถรันคำสั่งนี้ใน Terminal แยกแล้วกด **Refresh**:
  ```powershell
  claude -p "hi"
  ```

### หมายเหตุเรื่อง Antigravity
- โปรแกรมดึงโควตา **กลุ่ม Gemini Models** (5 ชั่วโมง / 7 วัน) ผ่าน Antigravity CLI ด้วยคำสั่ง:
  ```powershell
  agy -p "/usage" --output-format json
  ```
  คำสั่ง `/usage` ทำงานในเครื่อง ไม่ส่งข้อความให้โมเดล จึงไม่กินโควตา ถ้าผลลัพธ์บอกว่ามีการใช้ token โปรแกรมจะหยุดดึงข้อมูล Antigravity จนกว่าจะเปิดโปรแกรมใหม่
- ต้องติดตั้ง Antigravity CLI และ login ไว้ก่อน:
  ```powershell
  winget install --id Google.AntigravityCLI
  ```
  ถ้าติดตั้งไว้ที่อื่น กำหนดตำแหน่งไฟล์ได้ด้วย environment variable `ANTIGRAVITY_CLI_PATH`
- กลุ่ม Claude and GPT models ของ Antigravity ยังไม่แสดงในโปรแกรม
- เปิดครบทั้ง 3 ตัว Widget จะขยายเป็น 2 คอลัมน์อัตโนมัติ

### ตัวเลขสีจาง
- ถ้าดึงข้อมูลไม่ได้ (เช่น login หมดอายุ หรือเน็ตหลุด) โปรแกรมจะแสดงตัวเลขล่าสุดที่เคยดึงได้เป็นสีจาง เอาเมาส์ชี้ที่แถวเพื่อดูว่าเป็นข้อมูลเมื่อไรและดึงไม่ได้เพราะอะไร
- ถ้ารอบนั้นรีเซ็ตไปแล้ว จะแสดง `--%` เพราะตัวเลขเดิมใช้ไม่ได้แล้ว

### ตำแหน่งไฟล์ตั้งค่า
ค่าตั้งค่าทั้งหมดบันทึกอัตโนมัติในรูปแบบ JSON ที่:
```text
%LOCALAPPDATA%\CodexTaskbarMonitor\settings.json
```

---

## การถอนการติดตั้ง (Uninstall)

1. **ปิดการเปิดพร้อม Windows:** คลิกขวาที่ไอคอน System Tray → **Settings** → เอาติ๊ก **เปิดโปรแกรมอัตโนมัติพร้อม Windows** ออก
   *(หรือลบ shortcut `Codex Taskbar Monitor.lnk` ในโฟลเดอร์ Startup: กด Win+R พิมพ์ `shell:startup` แล้ว Enter)*
2. **ปิดโปรแกรม:** คลิกขวาที่ไอคอน System Tray → **Exit**
3. **ลบไฟล์โปรแกรม:** ลบโฟลเดอร์ที่คัดลอก `CodexTaskbarMonitor.exe` ไปวางไว้ (เช่น `%LOCALAPPDATA%\Programs\CodexTaskbarMonitor\`)
4. **ลบไฟล์ตั้งค่า (ถ้าต้องการล้างข้อมูลทั้งหมด):** ลบโฟลเดอร์:
   ```text
   %LOCALAPPDATA%\CodexTaskbarMonitor
   ```

---

## สำหรับนักพัฒนา (Build & Publish)

ต้องการ .NET 10 SDK (`net10.0-windows`):

```powershell
# Build และรันทดสอบ (ปิดตัวที่รันอยู่ใน System Tray ก่อนเสมอ)
dotnet build
dotnet run

# Publish เป็นไฟล์ .exe แบบ self-contained single-file (win-x64)
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```
