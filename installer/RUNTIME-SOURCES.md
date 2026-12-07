# Runtime source and licenses for v1.0.8

The Windows installer bundles the standalone GUI, hardware backend, and their runtime dependencies. The GUI as distributed with PyQt6 is available under GPL-3.0. Project-owned source is also available separately under the repository's MIT license. The separate .NET backend and all third-party components retain their respective licenses. The tag contains the application source, UI resources, hardware backend, and build and installer scripts. The release includes the runtime license texts as a companion archive. [Application source and build instructions](../src/Mechrevo14x.CurveGui/README.md) · [GPL-3.0](https://www.gnu.org/licenses/gpl-3.0.html)

| Bundled component | Source and license |
| --- | --- |
| PyQt6 6.10.2 | GPL-3.0. Use the source distribution on the [PyPI version page](https://pypi.org/project/PyQt6/6.10.2/#files). |
| PyQt6-sip 13.13.1 | See the source distribution and its license on the [PyPI version page](https://pypi.org/project/PyQt6-sip/13.13.1/#files). |
| Qt 6.10.2 | The dynamically loaded Qt DLLs come from the LGPL-3.0 [PyQt6-Qt6 wheel](https://pypi.org/project/PyQt6-Qt6/6.10.2/). [Qt source archives and module notices](https://download.qt.io/archive/qt/6.10/6.10.2/single/) · [LGPL-3.0](https://www.gnu.org/licenses/lgpl-3.0.html) |
| Python 3.13.12 | PSF license and bundled-component notices. [Source and release files](https://www.python.org/downloads/release/python-31312/) · [Windows external build dependencies](https://github.com/python/cpython/blob/v3.13.12/PCbuild/get_externals.bat) |
| PyInstaller 6.18.0 and hooks-contrib 2026.10 | Upstream licenses, including the bootloader distribution exception. [PyInstaller source](https://pypi.org/project/pyinstaller/6.18.0/#files) · [Hooks source](https://pypi.org/project/pyinstaller-hooks-contrib/2026.10/#files) |
| .NET 10.0.15 Windows x64 | [Build source](https://github.com/dotnet/dotnet/tree/8e0f8ed2312954727f8919d7d1c2f78b483b4ee7) · [Runtime source](https://github.com/dotnet/runtime/tree/v10.0.15). For `System.CodeDom` and `System.Management` 10.0.2, see their [build source](https://github.com/dotnet/dotnet/tree/44525024595742ebe09023abe709df51de65009b). For `System.IO.Ports` 10.0.3, see its [build source](https://github.com/dotnet/dotnet/tree/c2435c3e0f46de784341ac3ed62863ce77e117b4). |
| LibreHardwareMonitorLib 0.9.6 | MPL-2.0. [Package source and notices](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/3d331e3370efb858411f19511373eff65a218701) |
| BlackSharp.Core 1.0.7 | MPL-2.0. [Package source](https://github.com/Blacktempel/BlackSharp/tree/c70b735c6cec123ee8a046ac4a0bc6c606f52cf0) |
| DiskInfoToolkit 1.1.2 | MPL-2.0. [Package source](https://github.com/Blacktempel/DiskInfoToolkit/tree/25319eae5781e75bcf141e844ceab2afe94d40ea) |
| RAMSPDToolkit-NDD 1.4.2 | MPL-2.0. [Package source](https://github.com/Blacktempel/RAMSPDToolkit/tree/3b47b960e0830fef344624ad5e389675d5f0a1ce) |
| HidSharp 2.6.4 | Apache-2.0. [Upstream versioned source download](https://software.seekye.com/hidsharp) |
| Mono.Posix.NETStandard 1.0.0 | [Upstream package terms](https://www.nuget.org/packages/Mono.Posix.NETStandard/1.0.0) · [Mono.Posix source](https://github.com/mono/mono.posix) |
| Inno Setup 6.7.4 installer engine | [Upstream source and license](https://github.com/jrsoftware/issrc/tree/is-6_7_4) |

The Qt DLLs are kept separately in `_internal/PyQt6/Qt6/bin`. A compatible rebuilt Qt can replace those DLLs in the installed copy. You can also build an unsigned local application from source without using the original signing certificate. Use Python 3.13.12 on Windows with `PyQt6==6.10.2`, `PyQt6-Qt6==6.10.2`, `PyQt6-sip==13.13.1`, `PyInstaller==6.18.0`, and `pyinstaller-hooks-contrib==2026.10`. The native login launcher is built with [Zig 0.15.2](https://ziglang.org/download/).
