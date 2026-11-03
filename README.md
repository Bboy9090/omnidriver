# OmniDriver 🚀

**Cross-Platform Precision Driver Discovery, Heuristic Miracle Matcher, and Hardware Telemetry Suite**

OmniDriver is an open-source hardware diagnostics and driver management toolkit built for engineers, system administrators, and mobile hardware repair technicians. It bridges the gap between low-level hardware discovery and driver matching across **Windows**, **macOS**, and **Linux**.

---

## 🌟 Highlights

- **Hardware Diagnostics & Inventory**:
  - Deep enumeration of connected, disconnected, hidden, and errored devices.
  - **Generic Fallback Detection**: Automatically flags devices running on degraded inbox drivers (such as `msmouse.inf` or `basicdisplay.sys`) that lack vendor-specific features.
  - **Error Code Forensics**: Instantly detects and flags Windows PnP Error Codes (Code 10, Code 28, Code 43, etc.).
- **Smart "Miracle Matcher" Engine**:
  - Multi-tiered driver pairing algorithm:
    - `[100% EXACT]`: Hardware ID string match.
    - `[90-95% CORE]`: Vendor ID + Product ID + Interface match.
    - `[75-80% COMPATIBLE]`: Compatible class specification match.
    - `[60-70% HEURISTIC]`: Fallback matching based on vendor family and device class descriptors.
- **Boot Camp & Mac Hardware Restoration**:
  - Specialized diagnostic and recovery workflows for Apple hardware running Windows Boot Camp.
  - One-click restoration of MacBook Pro Precision Touchpad scrolling (`AmtPtpDevice.inf`) after corruption by mobile helper suites.
- **Mobile Flashing & Technician Mode**:
  - Real-time detection and driver conflict resolution for phone repair modes:
    - **Apple**: DFU, Recovery, Normal Mode
    - **Android**: ADB, Fastboot, FastbootD
    - **Qualcomm**: Emergency Download (EDL 9008)
    - **MediaTek**: MTK Preloader, BootROM (BROM)
    - **Samsung**: Odin / Download Mode
- **Zero-Dependency Web Dashboard**:
  - Built-in Node.js server that runs uniformly on macOS, Linux, and Windows with a clean browser UI.

---

## 📂 Repository Architecture

```text
omnidriver/
├── apps/
│   ├── windows-desktop/          # C# .NET Windows Forms native application
│   │   ├── DeviceScanner.cs      # SetupAPI & PnP device enumeration
│   │   ├── DriverInstaller.cs    # Driver staging, INF installation, DIFxAPI
│   │   ├── MatchingEngine.cs     # HWID heuristic matching
│   │   ├── SmartPhoneGuardian.cs # Mobile device flashing mode detector
│   │   ├── MainForm.cs           # Main GUI application
│   │   └── amtptp/               # Precision Touchpad driver package
│   │
│   └── crossplatform-web/        # Zero-dependency Node.js web dashboard
│       ├── server.js             # HTTP/REST API & multi-platform scanner
│       ├── scan_devices.ps1      # PowerShell device telemetry script
│       ├── public/               # Frontend UI (HTML5, CSS3, Vanilla JS)
│       ├── start_macos.sh        # macOS one-click launcher
│       └── start_linux.sh        # Linux launcher
│
├── docs/                         # Detailed guides and forensic notes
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

On macOS, the scanner uses native `system_profiler` and IOKit queries to enumerate USB and PCI peripherals.

---

### 2. Running on Windows (Native Desktop Client)

The Windows Desktop client provides direct access to Windows SetupAPI, driver staging, and INF registration:

1. Open `apps/windows-desktop` on Windows.
2. Compile with MSBuild / .NET Framework (`csc.exe` or Visual Studio):
   ```cmd
   csc /target:winexe /out:OmniDriver.exe /win32icon:omnidriver.ico *.cs
   ```
3. Run `OmniDriver.exe` as Administrator to enable PnP driver staging and trackpad repair.

---

## 📖 Boot Camp MacBook Trackpad Recovery

If you are dual-booting Windows on an Intel MacBook Pro and lost two-finger scrolling or pinch-to-zoom after running third-party driver or mobile tools:
1. Refer to [docs/TRACKPAD_AND_BOOTCAMP.md](docs/TRACKPAD_AND_BOOTCAMP.md) for root-cause analysis.
2. Use the built-in **AmtPtpDevice** installer in OmniDriver to rebind `VID_05AC&PID_0340&MI_02` to the Microsoft-signed Precision Touchpad driver.

---

## 🛠 Contributing & Development

Contributions to hardware definitions, driver heuristics, and platform scanners are welcome!

1. Fork the repository.
2. Create your feature branch (`git checkout -b feature/new-scanner`).
3. Commit your changes (`git commit -m 'Add support for additional USB controllers'`).
4. Push to the branch (`git push origin feature/new-scanner`).
5. Open a Pull Request.

---

## 📄 License

Distributed under the [MIT License](LICENSE).
