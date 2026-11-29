param([string]$Root)
$map = [ordered]@{ 'Admin'='Administration'; 'Attractions'='TripPlanning'; 'Trip'='TripPlanning'; 'Auth'='Authentication'; 'ConnectMe'='ConnectMe'; 'Health'='Health'; 'HomeProfile'='HomeProfile'; 'Profile'='HomeProfile'; 'Provider'='ServiceProvider'; 'ServiceCategories'='ServiceProvider'; 'Help'='HelpMe'; 'Notification'='Notifications' }
$rows = @()
$gates = @{}
foreach ($c in 'AttractionsController.cs','TripsController.cs','TripLifecycleController.cs','TripStopsController.cs') { $gates[$c]='TripPlanning:Enabled' }
foreach ($c in 'ConnectMeController.cs','ConnectMeMessagesController.cs') { $gates[$c]='ConnectMe:Enabled' }
foreach ($c in 'AdminAuditController.cs','AdminCategoriesController.cs','AdminDashboardController.cs','AdminProvidersController.cs','AdminReportsController.cs','AdminUsersController.cs') { $gates[$c]='Administration:Enabled' }
foreach ($c in 'ProviderController.cs','ServiceCategoriesController.cs','ProviderAssetsController.cs') { $gates[$c]='ServiceProviders:Enabled' }
$gates['HomeProfileSettingsController.cs']='HomeProfileSettingsDemo:Enabled'
$gates['NotificationsController.cs']='Notifications:ApiEnabled (feature provider added; host wiring PENDING approval)'
$gates['HelpMeController.cs']='HelpMe:Enabled (feature provider added; host wiring PENDING approval)'
if (Test-Path (Join-Path $Root 'Controllers\Authentication\AuthenticationControllerFeatureProvider.cs')) { $gates['AuthController.cs']='Authentication:Enabled' }
Get-ChildItem -Path (Join-Path $Root 'Controllers') -Recurse -Filter *.cs | ForEach-Object {
  $s = Get-Content $_.FullName -Raw
  if ($s -notmatch '\[Http(Get|Post|Put|Patch|Delete)') { return }
  $base = ''; if ($s -match '\[Route\("([^"]*)"\)\]') { $base = $Matches[1] }
  $non = $s -match '\[[^\]]*\bNonController\b'
  $cauth = ''; if ($s -match '(?m)^\s*\[(Authorize[^\]]*)\]') { $cauth = $Matches[1] }
  $lines = $s -split "`n"
  $key = $_.Name -replace 'Controller\.cs$',''
  $mod = '?'; foreach ($k in $map.Keys) { if ($key.StartsWith($k)) { $mod = $map[$k]; break } }
  for ($i=0; $i -lt $lines.Length; $i++) {
    $m = [regex]::Match($lines[$i], '\[Http(Get|Post|Put|Patch|Delete)(?:\("([^"]*)"\))?')
    if (-not $m.Success) { continue }
    $j=$i; $attrs=''
    while ($j -lt $lines.Length -and $lines[$j] -notmatch '^\s*(public|private|internal)\b') { $attrs += $lines[$j]; $j++ }
    $sig = (($lines[$j..([Math]::Min($j+3,$lines.Length-1))]) -join ' ')
    while ($sig -match '<[^<>]*>') { $sig = $sig -replace '<[^<>]*>','' }
    $name='?'; if ($sig -match '(\w+)\s*\(') { $name=$Matches[1] }
    $auth=$cauth; if ($attrs -match '\[(Authorize[^\]]*|AllowAnonymous)\]') { $auth=$Matches[1] }
    if (-not $auth) { $auth='(none)' }
    $t=$m.Groups[2].Value
    if ($t.StartsWith('~')) { $route=$t.Substring(1) } elseif ($t) { $route="$base/$t" } else { $route=$base }
    $rows += [pscustomobject]@{ Module=$mod; Controller=$_.Name; Method=$m.Groups[1].Value.ToUpper(); Route='/'+$route.Trim('/'); Action=$name; Authorization=$auth; SourceStatus=$(if($s.Contains('AuthenticationUnavailable()')){'PLACEHOLDER_503'}else{'IMPLEMENTED'}); Registration=$(if(-not $non){'ALWAYS'}elseif($gates.ContainsKey($_.Name)){$gates[$_.Name]}else{'UNREGISTERED'}) }
  }
}
$rows | Sort-Object Module,Controller,Route,Method | ConvertTo-Csv -NoTypeInformation



