# KolayExpert: DLL'i SolidWorks dışında yükleyip gerçek hatayı gösterir (tani.bat tarafından çağrılır)
$dll = Join-Path $PSScriptRoot "bin\Release\KolayExpert.dll"
"[7] DLL yükleme testi (SolidWorks dışında)"
"  PowerShell: " + [Environment]::Version + "  64-bit: " + [Environment]::Is64BitProcess
foreach ($f in @($dll, (Join-Path $PSScriptRoot "bin\Release\SolidWorks.Interop.sldworks.dll"))) {
  $z = Get-Item $f -Stream Zone.Identifier -ErrorAction SilentlyContinue
  if ($z) { "  ENGELLİ (internetten indirilmiş işareti): $f" } else { "  engel yok: " + (Split-Path $f -Leaf) }
}
try {
  $a = [Reflection.Assembly]::LoadFrom($dll)
  "  Assembly yüklendi: " + $a.FullName
  try { $null = $a.GetTypes(); "  Tüm tipler yüklendi" }
  catch [Reflection.ReflectionTypeLoadException] {
    "  TİP YÜKLEME HATASI:"
    $_.Exception.LoaderExceptions | Select-Object -First 5 | ForEach-Object { "    " + $_.Message }
  }
  $t = $a.GetType("KolayExpert.SwAddin")
  $o = [Activator]::CreateInstance($t)
  "  SwAddin nesnesi oluşturuldu"
} catch { "  HATA: " + $_.Exception.ToString() }
try { $c = New-Object -ComObject KolayExpert.SwAddin; "  COM üzerinden oluşturuldu (KolayExpert.SwAddin)" }
catch { "  COM HATASI: " + $_.Exception.Message }
