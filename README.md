# OmniDriver 🚀

[![OmniDriver CI](https://github.com/Bboy9090/omnidriver/actions/workflows/ci.yml/badge.svg)](https://github.com/Bboy9090/omnidriver/actions)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](https://opensource.org/licenses/MIT)
[![Platforms: Windows | macOS | Linux](https://img.shields.io/badge/Platforms-Windows%20%7C%20macOS%20%7C%20Linux-brightgreen.svg)]()
[![Node: >=18](https://img.shields.io/badge/Node.js-%3E%3D18.x-green.svg)]()
[![.NET: 4.7.2+](https://img.shields.io/badge/.NET-Framework%204.7.2%2B-purple.svg)]()

**Cross-Platform Precision Driver Discovery, Heuristic Miracle Matcher, and Hardware Telemetry Suite**

OmniDriver is an open-source hardware diagnostics, forensic auditing, and driver management toolkit built for engineers, system administrators, and mobile hardware repair technicians. It bridges the gap between low-level hardware discovery and driver matching across **Windows**, **macOS**, and **Linux**.

---

## 🌟 Highlights

- **Hardware Diagnostics & Inventory**:
  - Deep enumeration of connected, disconnected, hidden, and errored devices.
  - **Generic Fallback Detection**: Automatically flags devices running on degraded inbox drivers (such as `msmouse.inf` or `basicdisplay.sys`) that lack vendor-specific features.
  - **Error Code Forensics**: Instantly detects and flags Windows PnP Error Codes (Code 10, Code 28, Code 43, etc.).
- **Smart "Miracle Matcher" Engine**:
  - The cross-platform web matcher reports `EXACT_ID_MATCH` only for complete canonical IDs equal to the catalog string, including a required interface; no numeric confidence or probability.
  - Other results are `VENDOR_FAMILY_CANDIDATE` or `NAME_HEURISTIC_CANDIDATE`. A hardware-ID match is not package, signature, OS/architecture, or installation verification.
  - Catalog metadata is unverified. The web installation paths remain disabled; the existing Windows desktop matcher is a separate implementation whose numeric scores and native repair paths are not qualified by the web evidence.
- **MacBook Pro Boot Camp Specialization**:
  - Specialized diagnostic and recovery workflows for Apple hardware running Windows Boot Camp.
  - One-click restoration of MacBook Pro Precision Touchpad scrolling (`AmtPtpDevice.inf`) after corruption by mobile helper suites.
- **Mobile Flashing & Technician Mode**:
  - Real-time detection and driver conflict resolution for phone repair modes across Windows and macOS:
    - **Apple**: DFU, Recovery Mode, Normal Mode (iOS Active)
    - **Android**: ADB, Fastboot, FastbootD
    - **Qualcomm**: Emergency Download (EDL 9008)
    - **MediaTek**: MTK Preloader, BootROM (BROM)
    - **Samsung**: Odin / Download Mode
- **Zero-Dependency Web Dashboard**:
  - Built-in Node.js server that runs uniformly on macOS, Linux, and Windows with a clean browser UI.

---

## 🏗 System Architecture

```mermaid
flowchart TD
    subgraph Clients["Clients"]
        W["Windows Desktop Client (C# .NET WinForms)"]
        B["Browser Dashboard (HTML5 / Vanilla JS)"]
    end

    subgraph CoreEngine["OmniDriver Core Engine"]
        S["Server / API Layer (Node.js)"]
        M["Miracle Matcher Algorithm"]
        T["Phone Mode Classifier (EDL, DFU, Fastboot, MTK)"]
    end

    subgraph OSAdapters["OS Hardware Adapters"]
        WIN["Windows: SetupAPI & PnP Registry"]
        MAC["macOS: IOKit & ioreg / system_profiler"]
        LIN["Linux: lspci & lsusb"]
    end

    W --> WIN
    B --> S
    S --> M
    S --> T
    S --> WIN
    S --> MAC
    S --> LIN
```

---

## 📱 Mobile Diagnostic Matrix

OmniDriver automatically parses USB descriptors to identify mobile devices in service states:

| Platform / SoC | Mode | VID | PID | Description |
| :--- | :--- | :--- | :--- | :--- |
| **Apple iOS** | Recovery Mode | `0x05AC` | `0x1281` | Recovery bootloader active for restore/DFU entry |
| **Apple iOS** | DFU Mode | `0x05AC` | `0x1227` | Direct Firmware Upgrade (low-level bootrom) |
| **Google / Android** | Fastboot | `0x18D1` | `0xD00D` | Android bootloader flashing mode |
| **Google / Android** | ADB Interface | `0x18D1` | `0x4EE7` | Android Debug Bridge daemon active |
| **Qualcomm** | EDL Mode | `0x05C6` | `0x9008` | Emergency Download mode (Firehose programmer) |
| **MediaTek** | Preloader / BROM | `0x0E8D` | `0x0003` | MTK USB VCOM port for SP Flash Tool (driver binding only) |
| **Samsung** | Download / Odin | `0x04E8` | `0x685D` | Samsung Odin protocol download mode |

---

## 📂 Repository Architecture

```text
omnidriver/
├── .github/
│   └── workflows/
│       ├── ci.yml                # Multi-OS test matrix & Windows MSBuild compiler
│       └── release.yml           # Automated release packaging on v* tags
├── apps/
│   ├── windows-desktop/          # C# .NET Windows Forms native application
│   │   ├── DeviceScanner.cs      # SetupAPI & PnP device enumeration
│   │   ├── DriverInstaller.cs    # Driver staging, INF installation, DIFxAPI
│   │   ├── MatchingEngine.cs     # HWID heuristic matching
│   │   ├── SmartPhoneGuardian.cs # Mobile device flashing mode detector
│   │   ├── MainForm.cs           # Main GUI application
│   │   ├── OmniDriver.csproj     # MSBuild project definition
│   │   └── amtptp/               # Precision Touchpad driver package
│   │
│   └── crossplatform-web/        # Zero-dependency Node.js web dashboard
│       ├── server.js             # HTTP/REST API & ioreg/PnP hardware scanner
│       ├── test.js               # Cross-platform unit tests
│       ├── scan_devices.ps1      # PowerShell device telemetry script
│       ├── public/               # Frontend UI (HTML5, CSS3, Vanilla JS)
│       ├── start_macos.sh        # macOS one-click launcher
│       └── start_linux.sh        # Linux launcher
│
├── docs/                         # Forensic guides & trackpad recovery notes
│   └── TRACKPAD_AND_BOOTCAMP.md  # Boot Camp trackpad driver recovery documentation
├── .gitignore
├── LICENSE
└── README.md
```

---

## 🚀 Quick Start

### 1. Running the Cross-Platform Web Dashboard (macOS & Linux)

The web dashboard runs on standard Node.js without requiring third-party `npm` modules:

```bash
# Navigate to the web app directory
cd apps/crossplatform-web

# On macOS:
chmod +x start_macos.sh
./start_macos.sh

# Or run directly with Node.js:
node server.js
```

Then open your browser to **`http://localhost:54321`**.

On macOS, the scanner leverages native `ioreg` queries for instantaneous USB peripheral discovery, including live connected iPhones, iPads, and mobile diagnostic modes.

---

### 2. Running on Windows (Native Desktop Client)

The Windows Desktop client provides direct access to Windows SetupAPI, driver staging, and INF registration:

1. Open `apps/windows-desktop` on Windows.
2. Compile with MSBuild / .NET Framework:
   ```cmd
   csc /target:winexe /out:OmniDriver.exe /win32icon:omnidriver.ico /win32manifest:app.manifest /r:System.Windows.Forms.dll,System.Drawing.dll,System.Management.dll *.cs
   ```
3. Run `OmniDriver.exe` as Administrator to enable PnP driver staging and trackpad repair.

---

## 🧪 Running Tests

To execute the unit test suite locally:

```bash
cd apps/crossplatform-web
npm test
```

---

## 📖 Boot Camp Trackpad Recovery

If you are dual-booting Windows on an Intel MacBook Pro and lost two-finger scrolling or pinch-to-zoom after running third-party driver or mobile tools:
1. Refer to [docs/TRACKPAD_AND_BOOTCAMP.md](docs/TRACKPAD_AND_BOOTCAMP.md) for root-cause analysis.
2. Use the built-in **AmtPtpDevice** installer in OmniDriver to rebind `VID_05AC&PID_0340&MI_02` to the Microsoft-signed Precision Touchpad driver.

---

## 📄 License

Distributed under the [MIT License](LICENSE).
