# SpliceLocal

A high-performance, local sample manager inspired by Splice, built with C# and Avalonia UI.

## Features

- **Smart Import:** Drag and drop folders to automatically import and tag samples (Key, BPM, Category).
- **Global Pool:** Search and filter all your samples in one place.
- **Waveform Visualization:** Real-time waveform rendering of samples.
- **Instant Playback:** Click to play.
- **Drag & Drop to DAW:** Drag a sample from the list directly into your DAW (Ableton, FL Studio, Logic, etc.).
- **Favorites:** Mark your best samples.
- **Cross-Platform:** Runs on Windows and macOS.

## Prerequisites

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) or higher.

## How to Build

### Windows

1.  Open a terminal in the project root.
2.  Run the publish command:
    ```powershell
    dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
    ```
3.  The executable `SpliceLocal.exe` will be in `SpliceLocal\bin\Release\netX.0\win-x64\publish\`.

### macOS

1.  Open a terminal in the project root.
2.  Run the publish command:
    ```bash
    dotnet publish -c Release -r osx-x64 --self-contained
    # Or for Apple Silicon (M1/M2/M3)
    dotnet publish -c Release -r osx-arm64 --self-contained
    ```
3.  To create a runnable App Bundle (`.app`):
    -   Create a folder structure: `SpliceLocal.app/Contents/MacOS` and `SpliceLocal.app/Contents/Resources`.
    -   Copy the published files into `SpliceLocal.app/Contents/MacOS`.
    -   Rename the main executable `SpliceLocal` (no extension) to match the bundle name if needed, or create an `Info.plist`.

    *Simplified method (Command Line):*
    ```bash
    # Publish
    dotnet publish -c Release -r osx-arm64 -o build_mac

    # Create App Structure
    mkdir -p SpliceLocal.app/Contents/MacOS
    mkdir -p SpliceLocal.app/Contents/Resources

    # Copy files
    cp -r build_mac/* SpliceLocal.app/Contents/MacOS/

    # Create simple Info.plist
    cat > SpliceLocal.app/Contents/Info.plist <<EOF
    <?xml version="1.0" encoding="UTF-8"?>
    <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
    <plist version="1.0">
    <dict>
        <key>CFBundleExecutable</key>
        <string>SpliceLocal</string>
        <key>CFBundleIconFile</key>
        <string>AppIcon</string>
        <key>CFBundleName</key>
        <string>SpliceLocal</string>
        <key>CFBundleIdentifier</key>
        <string>com.jules.splicelocal</string>
        <key>CFBundlePackageType</key>
        <string>APPL</string>
        <key>CFBundleShortVersionString</key>
        <string>1.0</string>
    </dict>
    </plist>
    EOF

    # Make executable
    chmod +x SpliceLocal.app/Contents/MacOS/SpliceLocal
    ```

## Usage

1.  Launch the application.
2.  **Import Samples:** Drag a folder containing audio samples (WAV, MP3, AIFF) from your file explorer onto the application window.
3.  Wait for the scan to complete.
4.  **Browse:** Use the search bar or sidebar to navigate.
5.  **Preview:** Click the play icon on a sample row.
6.  **Export:** Click and drag a sample row out of the application into your DAW or desktop.

## Troubleshooting

-   **Audio not playing on Linux:** Ensure `pulseaudio` or `alsa` is configured.
-   **Audio not playing on Mac:** Ensure you have permissions. The app uses `afplay` (system default) or internal decoders.
-   **Drag & Drop not working:** Ensure you are not running the app as Administrator (Windows) while dragging from a non-admin Explorer.
