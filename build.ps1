param([string]$Bin=$env:GHPC_BIN)
$ErrorActionPreference='Stop'
$dev=$PSScriptRoot
if(!$Bin){throw 'Pass -Bin or set GHPC_BIN to the folder containing GHPC.exe'}
$game=(Resolve-Path -LiteralPath $Bin).Path
if(!(Test-Path -LiteralPath "$game/GHPC.exe")){throw 'GHPC.exe missing'}
$cache=Join-Path $dev 'Staging'
[IO.Directory]::CreateDirectory($cache)|Out-Null
$output=Join-Path $cache 'T72B1985.dll'
$sdk=(& dotnet --list-sdks | Select-Object -Last 1) -replace '^([^ ]+) \[(.*)\]$','$2\$1'
$compiler=Join-Path $sdk 'Roslyn\bincore\csc.dll'
$managed=Join-Path $game 'GHPC_Data\Managed'
$refs=@('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','Assembly-CSharp.dll','GHPC.Rendering.dll','Unity.Mathematics.dll','Rewired_Core.dll','Newtonsoft.Json.dll','Unity.Addressables.dll','Unity.ResourceManager.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.IMGUIModule.dll','UnityEngine.InputLegacyModule.dll','UnityEngine.UI.dll','UnityEngine.UIModule.dll','Unity.Postprocessing.Runtime.dll','UnityEngine.JSONSerializeModule.dll','UnityEngine.ImageConversionModule.dll','UnityEngine.AssetBundleModule.dll','UnityEngine.PhysicsModule.dll','UnityEngine.ParticleSystemModule.dll')|ForEach-Object {Join-Path $managed $_}
$refs+=Join-Path $managed 'UnityEngine.TextRenderingModule.dll'
$refs+=@((Join-Path $game 'MelonLoader\net35\MelonLoader.dll'),(Join-Path $game 'MelonLoader\net35\0Harmony.dll'),(Join-Path $game 'MelonLoader\net35\Tomlet.dll'))
foreach($ref in $refs){if(!(Test-Path -LiteralPath $ref)){throw "Reference missing: $ref"}}
$args=@('/nologo','/nostdlib+','/target:library','/langversion:latest','/optimize+','/deterministic+','/nowarn:0649',('/out:"'+$output+'"'))
$args+=('/resource:"'+(Join-Path $dev 'Runtime\t72b_seasons.bytes')+'",Kare.Season')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\rig.json')+'",T72B1985.rig.json')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\composite.json')+'",T72B1985.composite.json')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\armor_config.json')+'",T72B1985.armor_config.json')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\shell_armor.bytes')+'",T72B1985.shell_armor.bytes')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\shell_values.json')+'",T72B1985.shell_values.json')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\optic_1a40.bytes')+'",T72B1985.optic_1a40.bytes')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\K10T_reticle_1024_transparent.png')+'",K10T.day.png')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\K10T_reticle_1024_glow.png')+'",K10T.glow.png')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\K10T.mount.png')+'",K10T.mount.png')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\fuel_1985.bytes')+'",T72B1985.fuel_1985.bytes')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\rig1989.json')+'",T72B1989.rig.json')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\canvas1985.bytes')+'",T72B1985.canvas.bytes')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\canvas1989.bytes')+'",T72B1989.canvas.bytes')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\seams1985.bytes')+'",T72B1985.seams.bytes')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\seams1989.bytes')+'",T72B1989.seams.bytes')
$args+=('/resource:"'+(Join-Path $dev 'Runtime\shell_armor_1989.bytes')+'",T72B1989.shell_armor.bytes')
$args+=($refs|ForEach-Object {'/reference:"'+$_+'"'})
$args+=(Get-ChildItem -LiteralPath (Join-Path $dev 'Runtime') -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { '"'+$_.FullName+'"' })
$rsp=Join-Path $cache 'csc.rsp';$args|Set-Content -LiteralPath $rsp -Encoding UTF8
& dotnet $compiler /noconfig ('@'+$rsp)
if($LASTEXITCODE -ne 0){throw "Compilation failed: $LASTEXITCODE"}
Get-Item -LiteralPath $output|Select-Object FullName,Length
