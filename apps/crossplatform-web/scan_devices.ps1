$ErrorActionPreference = 'SilentlyContinue'

$seenIds = @{}
$devs = New-Object System.Collections.Generic.List[Object]

function Classify-PhoneDevice($hwStr, $name, $svc, $errCode, $upFilters, $lowFilters) {
    $info = @{
        IsPhone = $false
        FlashingMode = "None"
        FlashingConflict = ""
        Chipset = "Standard"
        PowerState = "Unknown"
        HandshakeWindow = "Standard"
        RecommendedAction = "None"
    }

    # 1. Qualcomm Snapdragon (EDL 9008 / Firehose / Diagnostics)
    $isQualcomm = ($hwStr -match "VID_05C6|QUALCOMM|QHSUSB|QUSB_BULK|VID_04E8&PID_7001|VID_04E8&PID_6601") -or
                  ($name -match "QUALCOMM|QDLOADER|QUSB_BULK|QHSUSB") -or
                  ($svc -match "qcser|qcusbser|qdbusb")

    if ($isQualcomm) {
        $info.IsPhone = $true
        $info.Chipset = "Qualcomm Snapdragon"

        if ($hwStr -match "PID_9008|QHSUSB_BULK|QUSB_BULK|VID_04E8&PID_7001" -or $name -match "9008|QUSB_BULK|QHSUSB") {
            $info.PowerState = "PoweredOff_Edl9008_Firehose"
            $info.FlashingMode = "Qualcomm Snapdragon 9008 (EDL / Sahara Firehose)"
            $info.HandshakeWindow = "Sahara Handshake Active (Ready for Firehose ELF/MBN)"
            $info.RecommendedAction = "Device is in Powered-Off EDL 9008 Mode! Ready for Firehose flashing in UAT PRO / SamFwTool."

            if ($errCode -eq 28 -or $name -match "QUSB_BULK" -or $name -match "QHSUSB") {
                $info.FlashingConflict = "Latched as QUSB_BULK without QDLoader driver. Auto-Grab will force-bind qcser.inf."
            }
        }
        elseif ($hwStr -match "PID_9006") {
            $info.PowerState = "PoweredOff_Edl9008_Firehose"
            $info.FlashingMode = "Qualcomm 9006 (Diagnostic / Raw Disk)"
            $info.HandshakeWindow = "Persistent Raw Disk"
            $info.RecommendedAction = "Direct raw partition eMMC read/write mode."
        }
        elseif ($hwStr -match "PID_900E|PID_9025|PID_9091|PID_9011") {
            $info.PowerState = "PoweredOn_MtpAdb"
            $info.FlashingMode = "Qualcomm HS-USB Diagnostics / Modem (Powered ON)"
            $info.HandshakeWindow = "Persistent COM Port"
            $info.RecommendedAction = "Modem / Diagnostic port active. To flash via Firehose, reboot to EDL 9008."
        }
        else {
            $info.PowerState = "Unknown"
            $info.FlashingMode = "Qualcomm Mobile Interface"
        }

        if (($upFilters + $lowFilters) -match "libusb|usbpcap") {
            $info.FlashingConflict = "Latched filter (libusb0/winusb) will cause Sahara Handshake timeout!"
        }
        return $info
    }

    # 2. MediaTek (MTK) (BROM / Preloader / DA / MTP)
    if ($hwStr -match "VID_0E8D" -or $name -match "MEDIATEK|MTK") {
        $info.IsPhone = $true
        $info.Chipset = "MediaTek (MTK)"

        if ($hwStr -match "PID_0003" -or $name -match "BOOTROM|BROM") {
            $info.PowerState = "PoweredOff_MtkBrom"
            $info.FlashingMode = "MediaTek BROM Mode (Powered Off)"
            $info.HandshakeWindow = "CRITICAL: 1.5 - 3.0 Seconds Handshake Window!"
            $info.RecommendedAction = "Connect phone powered off. Send handshake before Preloader jumps!"
        }
        elseif ($hwStr -match "PID_2000" -or $name -match "PRELOADER") {
            $info.PowerState = "PoweredOff_MtkPreloader"
            $info.FlashingMode = "MediaTek Preloader VCOM (Powered Off)"
            $info.HandshakeWindow = "Temporary Handshake (~2-5 sec)"
            $info.RecommendedAction = "Preloader active. Ready for DA handshake in SP Flash Tool / UAT PRO."
        }
        elseif ($hwStr -match "PID_2001" -or $name -match "DA USB VCOM") {
            $info.PowerState = "PoweredOff_MtkPreloader"
            $info.FlashingMode = "MediaTek DA USB VCOM (Download Agent Active)"
            $info.HandshakeWindow = "Continuous Download Agent Session"
            $info.RecommendedAction = "Flashing scatter payload in progress."
        }
        else {
            $info.PowerState = "PoweredOn_MtpAdb"
            $info.FlashingMode = "MediaTek Android / MTP Interface (Powered ON)"
            $info.HandshakeWindow = "Persistent"
            $info.RecommendedAction = "Powered on. Turn off phone and hold Vol Down or use Test Point for BROM."
        }

        if (($upFilters + $lowFilters) -match "libusb|winusb") {
            $info.FlashingConflict = "UpperFilter 'libusb0' is latched! Blocking UAT PRO / SP Flash COM port."
        }
        return $info
    }

    # 3. Samsung Mobile (Odin / Download / MTP)
    if ($hwStr -match "VID_04E8" -or $name -match "SAMSUNG") {
        $info.IsPhone = $true
        $info.Chipset = "Samsung Exynos / Snapdragon"

        if ($hwStr -match "PID_685D" -or $name -match "DOWNLOAD") {
            $info.PowerState = "SamsungDownload_Odin"
            $info.FlashingMode = "Samsung Odin Download Mode (Loke Bootloader)"
            $info.HandshakeWindow = "Continuous Flashing Session"
            $info.RecommendedAction = "Ready for TAR / MD5 flashing via Odin or SamFwTool."
        }
        elseif ($hwStr -match "PID_6860" -or $name -match "COMPOSITE|MTP") {
            $info.PowerState = "PoweredOn_MtpAdb"
            $info.FlashingMode = "Samsung Mobile Composite / MTP / ADB (Powered ON)"
            $info.HandshakeWindow = "Persistent (Powered ON)"
            $info.RecommendedAction = "Phone is Powered ON in normal Android OS. Use 1-Click ADB Reboot to EDL or Odin."
        }
        else {
            $info.PowerState = "PoweredOn_MtpAdb"
            $info.FlashingMode = "Samsung Mobile USB Device"
        }
        return $info
    }

    # 4. Android Bootloader / Fastboot
    if ($hwStr -match "VID_18D1|VID_2717" -or $name -match "FASTBOOT|BOOTLOADER") {
        if ($hwStr -match "PID_D00D" -or $name -match "FASTBOOT") {
            $info.IsPhone = $true
            $info.PowerState = "AndroidFastboot"
            $info.Chipset = "Google / Xiaomi / Universal Android"
            $info.FlashingMode = "Android Fastboot Bootloader Mode"
            $info.HandshakeWindow = "Continuous Fastboot Session"
            $info.RecommendedAction = "Ready for fastboot flash commands."
            return $info
        }
        elseif ($hwStr -match "PID_4EE2|PID_4EE0" -or $name -match "ADB") {
            $info.IsPhone = $true
            $info.PowerState = "PoweredOn_MtpAdb"
            $info.Chipset = "Universal Android"
            $info.FlashingMode = "Android ADB Interface (Powered ON)"
            $info.HandshakeWindow = "Persistent (Powered ON)"
            $info.RecommendedAction = "Ready for ADB commands: adb reboot edl / adb reboot download."
            return $info
        }
    }

    # 5. Apple Mobile (DFU / Recovery / Normal)
    if ($hwStr -match "VID_05AC" -and ($hwStr -match "PID_1227|PID_1281|PID_12A8|PID_12AB" -or $name -match "APPLE MOBILE")) {
        $info.IsPhone = $true
        $info.Chipset = "Apple Silicon / A-Series / T2"

        if ($hwStr -match "PID_1227") {
            $info.PowerState = "AppleDfuRecovery"
            $info.FlashingMode = "Apple Mobile Device (DFU Mode - Black Screen)"
            $info.HandshakeWindow = "Continuous DFU Session"
            $info.RecommendedAction = "Ready for iTunes restore, 3uTools, or checkm8 PwnDFU."
        }
        elseif ($hwStr -match "PID_1281") {
            $info.PowerState = "AppleDfuRecovery"
            $info.FlashingMode = "Apple Mobile Device (Recovery Mode)"
            $info.HandshakeWindow = "Continuous Recovery Session"
            $info.RecommendedAction = "Ready for iOS firmware update / restore."
        }
        else {
            $info.PowerState = "PoweredOn_MtpAdb"
            $info.FlashingMode = "Apple Mobile Device (Normal Powered ON)"
        }

        if ($svc -match "libusb") {
            $info.FlashingConflict = "Latched in PwnDFU (libusbK). 3uTools/iTunes will not recognize device."
        }
        return $info
    }

    return $info
}

# 1. Enumerate active devices via CIM
Get-CimInstance Win32_PnPEntity | ForEach-Object {
    $d = $_
    $devId = $d.DeviceID
    if ([string]::IsNullOrEmpty($devId)) { return }
    $seenIds[$devId] = $true

    $isGeneric = $false
    $svc = ($d.Service -as [string]).ToLowerInvariant()
    $name = ($d.Name -as [string]).ToLowerInvariant()
    $hwStr = (($d.HardwareID -join " ") + " " + $devId).ToUpperInvariant()
    
    if ($svc -match "mouhid|msmouse|kbdhid|basicdisplay|input" -or $name -match "generic|standard|hid-compliant") {
        if ($hwStr -match "VID_05AC|UP:000D_U:0005|VEN_10DE|VEN_1002|VEN_8086|VID_046D") {
            $isGeneric = $true
        }
    }
    if ($devId -match "0340&MI_02") { $isGeneric = $true }

    # Query registry for UpperFilters and LowerFilters
    $upFilters = @()
    $lowFilters = @()
    $regPath = "HKLM:\SYSTEM\CurrentControlSet\Enum\$devId"
    if (Test-Path $regPath) {
        $regProps = Get-ItemProperty -LiteralPath $regPath -ErrorAction SilentlyContinue
        if ($regProps.UpperFilters) { $upFilters = @($regProps.UpperFilters) }
        if ($regProps.LowerFilters) { $lowFilters = @($regProps.LowerFilters) }
    }

    $errCode = [int]$d.ConfigManagerErrorCode
    $phoneClass = Classify-PhoneDevice $hwStr $d.Name $d.Service $errCode $upFilters $lowFilters

    $devs.Add([PSCustomObject]@{
        Name = $d.Name
        DeviceId = $d.DeviceID
        Class = $d.PNPClass
        ClassGuid = $d.ClassGuid
        Service = $d.Service
        Manufacturer = $d.Manufacturer
        Status = $d.Status
        ErrorCode = $errCode
        HardwareIds = $d.HardwareID
        CompatibleIds = $d.CompatibleID
        IsGenericFallback = $isGeneric
        IsPresent = $true
        IsPhoneFlashingDevice = $phoneClass.IsPhone
        FlashingMode = $phoneClass.FlashingMode
        FlashingConflict = $phoneClass.FlashingConflict
        Chipset = $phoneClass.Chipset
        PowerState = $phoneClass.PowerState
        HandshakeWindow = $phoneClass.HandshakeWindow
        RecommendedAction = $phoneClass.RecommendedAction
        UpperFilters = $upFilters
        LowerFilters = $lowFilters
    })
}

# 2. Also check registry for hidden/offline phone flashing devices
$enumUsb = "HKLM:\SYSTEM\CurrentControlSet\Enum\USB"
if (Test-Path $enumUsb) {
    Get-ChildItem $enumUsb -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -match "^VID_(0E8D|05C6|04E8|18D1|05AC|2717)" } | ForEach-Object {
        $parent = $_.PSChildName
        Get-ChildItem $_.PSPath -ErrorAction SilentlyContinue | ForEach-Object {
            $inst = $_.PSChildName
            $fullId = "USB\$parent\$inst"
            if (-not $seenIds.ContainsKey($fullId)) {
                $seenIds[$fullId] = $true
                $p = Get-ItemProperty -LiteralPath $_.PSPath -ErrorAction SilentlyContinue
                $desc = if ($p.DeviceDesc) { $p.DeviceDesc } else { $p.FriendlyName }
                if ($desc -and $desc.StartsWith("@")) {
                    $semi = $desc.IndexOf(";")
                    if ($semi -gt 0) { $desc = $desc.Substring($semi + 1) }
                }
                if (-not $desc) { $desc = "Offline Phone / USB Device ($parent)" }

                $up = if ($p.UpperFilters) { @($p.UpperFilters) } else { @() }
                $low = if ($p.LowerFilters) { @($p.LowerFilters) } else { @() }

                $phoneClass = Classify-PhoneDevice $fullId.ToUpperInvariant() $desc $p.Service 0 $up $low

                $devs.Add([PSCustomObject]@{
                    Name = $desc
                    DeviceId = $fullId
                    Class = $p.Class
                    ClassGuid = $p.ClassGUID
                    Service = $p.Service
                    Manufacturer = $p.Mfg
                    Status = "Disconnected"
                    ErrorCode = 0
                    HardwareIds = @($p.HardwareID)
                    CompatibleIds = @($p.CompatibleIDs)
                    IsGenericFallback = $false
                    IsPresent = $false
                    IsPhoneFlashingDevice = $true
                    FlashingMode = if ($phoneClass.FlashingMode -ne "None") { "$($phoneClass.FlashingMode) (Offline)" } else { "Phone Flashing Device (Offline)" }
                    FlashingConflict = $phoneClass.FlashingConflict
                    Chipset = $phoneClass.Chipset
                    PowerState = $phoneClass.PowerState
                    HandshakeWindow = $phoneClass.HandshakeWindow
                    RecommendedAction = $phoneClass.RecommendedAction
                    UpperFilters = $up
                    LowerFilters = $low
                })
            }
        }
    }
}

$json = $devs | ConvertTo-Json -Depth 4 -Compress
$outPath = Join-Path $PSScriptRoot "devices.json"
[System.IO.File]::WriteAllText($outPath, $json, [System.Text.Encoding]::UTF8)
Write-Output "WROTE_JSON"
