# Foodera köməkçi proqramı (USB və COM cihazları üçün)

Kompüterə USB və ya COM ilə qoşulmuş cihazı şəbəkə cihazı kimi göstərir. Foodera onunla adi şəbəkə printeri və ya
tərəzisi kimi işləyir.

## Quraşdırma

1. Yığın: `dotnet publish src/DeviceAgent -c Release -r win-x64 --self-contained -o agent`
2. `agent/appsettings.json` faylında cihazları yazın:
   - USB printer: `{ "Type": "Printer", "ListenPort": 9100, "PrinterName": "Windows-dakı adı" }`
     (adları görmək üçün PowerShell: `Get-Printer`)
   - COM tərəzi: `{ "Type": "Serial", "ListenPort": 4001, "PortName": "COM3", "BaudRate": 9600 }`
3. Foodera serveri başqa kompüterdədirsə, onun IP-sini `AllowedClients` siyahısına yazın və Windows Firewall-da portu açın.
4. `Foodera.DeviceAgent.exe` işə salın (avtomatik açılması üçün Task Scheduler istifadə edin).

## Foodera-da

- Printer: "Printerlər" səhifəsində IP = bu kompüterin IP-si, port = `ListenPort`.
- Tərəzi: "Tərəzilər" səhifəsində oxuma ünvanı = bu kompüterin daxili şəbəkə IP-si, port = `ListenPort`.

Onlayn (buludda olan) server mağazanın daxili şəbəkəsinə birbaşa çata bilmir; bu üsul lokal quraşdırma üçündür.
