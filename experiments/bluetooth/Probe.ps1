# Windows PowerShell 5.1. Inspect already-paired transmitters without pairing, writing settings or sending keys.
[CmdletBinding()]
param([string]$DeviceName)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$le = [Windows.Devices.Bluetooth.BluetoothLEDevice,Windows.Devices.Bluetooth,ContentType=WindowsRuntime]
$info = [Windows.Devices.Enumeration.DeviceInformation,Windows.Devices.Enumeration,ContentType=WindowsRuntime]
$collection = [Windows.Devices.Enumeration.DeviceInformationCollection,Windows.Devices.Enumeration,ContentType=WindowsRuntime]
$servicesType = [Windows.Devices.Bluetooth.GenericAttributeProfile.GattDeviceServicesResult,Windows.Devices.Bluetooth,ContentType=WindowsRuntime]
$charsType = [Windows.Devices.Bluetooth.GenericAttributeProfile.GattCharacteristicsResult,Windows.Devices.Bluetooth,ContentType=WindowsRuntime]
$asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
  $_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetGenericArguments().Length -eq 1 -and
  $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'
} | Select-Object -First 1

function Wait-Result($Operation, [type]$ResultType) {
  $task = $asTask.MakeGenericMethod($ResultType).Invoke($null, @($Operation))
  if (-not $task.Wait(15000)) { throw 'Bluetooth operation timed out.' }
  $value = $task.GetAwaiter().GetResult()
  Write-Output -NoEnumerate $value
}

$paired = Wait-Result ($info::FindAllAsync($le::GetDeviceSelectorFromPairingState($true))) $collection
$matches = @($paired | ForEach-Object { $_ } | Where-Object { $_.Name -like '*DJI*' })
if (-not $DeviceName) {
  if ($matches.Count -eq 0) { 'No paired DJI LE device visible to this Windows session.' }
  else { $matches | Select-Object -ExpandProperty Name }
  return
}
$chosen = @($matches | Where-Object Name -eq $DeviceName)
if ($chosen.Count -ne 1) { throw 'Select exactly one paired DJI device by its displayed name.' }
$device = Wait-Result ($le::FromIdAsync($chosen[0].Id)) $le
if (-not $device) { throw 'Windows denied access or the transmitter disconnected.' }
try {
  $result = Wait-Result ($device.GetGattServicesAsync()) $servicesType
  if ($result.Status -ne 'Success') { throw "Service discovery returned $($result.Status)." }
  try {
    foreach ($service in $result.Services) {
      $chars = Wait-Result ($service.GetCharacteristicsAsync()) $charsType
      if ($chars.Status -ne 'Success') { Write-Warning "Characteristic discovery returned $($chars.Status)."; continue }
      foreach ($item in $chars.Characteristics) {
        [pscustomobject]@{Service = $service.Uuid; Characteristic = $item.Uuid; Properties = $item.CharacteristicProperties}
      }
    }
  } finally { foreach ($service in $result.Services) { $service.Dispose() } }
} finally { $device.Dispose() }
