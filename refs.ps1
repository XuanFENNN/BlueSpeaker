$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$meta = "$env:WINDIR\System32\WinMetadata"
$refs = @("System.Runtime","System.Runtime.WindowsRuntime","System.Runtime.InteropServices.WindowsRuntime","System.Threading.Tasks","System.Collections","System.ObjectModel","System.Xaml","System.Windows.Forms","System.Drawing","WPF\PresentationCore","WPF\PresentationFramework","WPF\WindowsBase") | ForEach-Object {"/reference:$fx\$_.dll"}
$refs += @("Foundation","Media","Devices","Storage","System","Networking","ApplicationModel","UI") | ForEach-Object {"/reference:$meta\Windows.$_.winmd"}
