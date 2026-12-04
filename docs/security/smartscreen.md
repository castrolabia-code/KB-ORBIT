# Unsigned builds and Windows SmartScreen

KB - ORBIT builds are currently **not code-signed**. Castro Labs does not yet hold a code-signing
certificate, and the project will never ship a fake or self-made certificate presented as a real one.

## What users will see
Windows Defender SmartScreen may show **"Windows protected your PC"** when the installer or the portable
`KB-ORBIT.exe` is first run. This happens with any unsigned or newly published executable with little
download reputation. It does not mean that malware was detected.

To continue: **More info → Run anyway**. Only do this for files downloaded from the official release page.

## How to verify a download
Every build publishes `SHA256SUMS.txt`. In PowerShell:
```powershell
Get-FileHash .\KB-ORBIT-0.1.0-win-x64-setup.exe -Algorithm SHA256
```
The hash must match the line for that file in `SHA256SUMS.txt` from the same release.

## Plan
1. Obtain an OV or EV code-signing certificate (requires a paid purchase: needs authorisation from Castro Labs).
2. Sign `KB-ORBIT.exe`, the installer and the uninstaller in CI with the certificate stored as a protected secret.
3. Reputation builds up over downloads; EV certificates get it immediately.
