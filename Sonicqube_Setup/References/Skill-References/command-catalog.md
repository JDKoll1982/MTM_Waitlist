# Read-only command catalog

Run only where the command exists. Capture stdout/stderr and exit code without mutating the source system.

```powershell
$PSVersionTable
Get-ComputerInfo
Get-CimInstance Win32_OperatingSystem
Get-CimInstance Win32_ComputerSystem
Get-CimInstance Win32_Processor
Get-CimInstance Win32_BIOS
Get-ChildItem Env: | Select-Object -ExpandProperty Name
Get-Command pwsh,dotnet,git,gh,code,node,npm,nvm,python,uv,uvx,pandoc,typst,mysql,docker,wsl,java,winget -ErrorAction SilentlyContinue

dotnet --info
dotnet --list-sdks
dotnet --list-runtimes
dotnet workload list
dotnet tool list --global
winget --version
winget list
code --version
code --list-extensions --show-versions
node --version
npm --version
npm list --global --depth=0
python -c "import sys; print(sys.version); print(sys.executable)"
python -m pip list --format=json
uv --version
uv tool list
git --version
gh --version
copilot --version
copilot mcp list
```

Avoid commands that reveal tokens or credential contents. Do not run installers or package-manager install/update commands on the source workstation.
