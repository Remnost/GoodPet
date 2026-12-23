$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$refs = @(
    "$framework\WPF\PresentationCore.dll", "$framework\WPF\PresentationFramework.dll",
    "$framework\WPF\WindowsBase.dll", 'System.Xaml.dll', 'System.Xml.Linq.dll',
    'System.IO.Compression.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll'
)
$resources = @(
    '界面\Arc.xaml,Arc.xaml', '界面\SongDialog.xaml,SongDialog.xaml',
    '界面\PetMenu.xaml,PetMenu.xaml', '界面\Desktop.xaml,Desktop.xaml',
    '界面\Display.xaml,Display.xaml', '资源\charts.tsv,charts.tsv', '资源\Faces.zip,Faces.zip',
    '..\使用说明\LICENSE-Toolbelt.txt,LICENSE-Toolbelt.txt',
    '..\表格\谱面模板.xlsx,Charts.xlsx', '..\表格\古德互动台词.xlsx,Dialogue.xlsx'
)
$sources = @(
    'Display.cs', 'Dialogue.cs', 'Reactions.cs', 'Notices.cs', 'Stickers.cs', 'Rest.cs',
    'Tomato.cs', 'Desktop.cs', 'SongDialog.cs', 'Good.cs', 'Care.cs', 'ArcEngine.cs',
    'ArcHub.cs', 'Tagging.cs'
)
Push-Location -LiteralPath $PSScriptRoot
try {
    $options = @('/nologo', '/codepage:65001', '/target:winexe', '/out:..\GoodPet.exe')
    $options += $refs | ForEach-Object { "/r:$_" }
    $options += $resources | ForEach-Object { "/resource:$_" }
    $options += $sources | ForEach-Object { "源码\$_" }
    & $compiler @options
    if ($LASTEXITCODE -ne 0) { throw '编译失败，请检查报错及目标程序是否正在运行。' }
} finally {
    Pop-Location
}