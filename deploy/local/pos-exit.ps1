# Lets the till's "Çıxış" button close the app window, like Alt+F4. Run once on every till, as the Windows user who
# works there (no administrator needed):
#   powershell -ExecutionPolicy Bypass -File .\pos-exit.ps1            (-Remove takes it away again)
param([switch]$Remove)

$ErrorActionPreference = "Stop"
$folder = Join-Path $env:LOCALAPPDATA "IntegraPosExit"
$program = Join-Path $folder "pos-exit.exe"
$key = "HKCU:\Software\Classes\integra-exit"

if ($Remove) {
    if (Test-Path $key) { Remove-Item $key -Recurse -Force }
    if (Test-Path $program) { Remove-Item $program -Force }
    Write-Host "Silindi." -ForegroundColor Green
    return
}

# Any web page may call the scheme, so the program closes only a window that carries the caller's one-time code in its
# title, and never an ordinary browser window with tabs.
$source = @'
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

static class PosExit
{
    delegate bool EnumProc(IntPtr window, IntPtr parameter);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr parameter);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr window, StringBuilder text, int size);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);
    const uint WM_CLOSE = 0x0010;

    static void Main(string[] args)
    {
        Match match = Regex.Match(args.Length == 1 ? args[0] : "", "^integra-exit:([0-9a-f]{32})$");
        if (!match.Success) return;
        string code = match.Groups[1].Value;

        EnumWindows(delegate(IntPtr window, IntPtr parameter)
        {
            StringBuilder text = new StringBuilder(1024);
            GetWindowText(window, text, text.Capacity);
            string title = text.ToString().Replace("\u200b", "");
            bool tabs = title.EndsWith("Google Chrome") || title.EndsWith("Microsoft Edge");
            if (IsWindowVisible(window) && title.Contains(code) && !tabs) PostMessage(window, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            return true;
        }, IntPtr.Zero);
    }
}
'@

New-Item -ItemType Directory -Force $folder | Out-Null
if (Test-Path $program) { Remove-Item $program -Force }
Add-Type -TypeDefinition $source -OutputAssembly $program -OutputType WindowsApplication

New-Item "$key\shell\open\command" -Force | Out-Null
Set-ItemProperty $key "(default)" "Integra POS"
Set-ItemProperty $key "URL Protocol" ""
Set-ItemProperty "$key\shell\open\command" "(default)" "`"$program`" `"%1`""

Write-Host "Hazırdır. İlk dəfə Çıxış basanda brauzer soruşacaq: 'Həmişə icazə ver' işarələyib açın." -ForegroundColor Green
