[CmdletBinding()]
param(
    [ValidatePattern('^[a-zA-Z0-9_().:\\,-]+$')]
    [string] $SqlServer = 'localhost',

    [ValidatePattern('^[a-zA-Z][a-zA-Z0-9_]{0,99}$')]
    [string] $Database = 'RepairShopDemo',

    [Parameter(Mandatory)]
    [string] $ManagerEmail,

    [switch] $SeedDemo,

    [string] $DotNet = 'dotnet'
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot
$dotnetCommand = Get-Command $DotNet -CommandType Application -ErrorAction Stop
if ($SeedDemo) {
    $sqlcmd = Get-Command sqlcmd -CommandType Application -ErrorAction Stop
}

$password = Read-Host 'Initial manager password' -AsSecureString
$passwordBuffer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($password)
$previous = @{
    Connection = $env:ConnectionStrings__RepairShop
    Email = $env:Bootstrap__Email
    Password = $env:Bootstrap__Password
    DotNetRoot = $env:DOTNET_ROOT
}

Push-Location -LiteralPath $repository
try {
    if ([IO.Path]::IsPathRooted($DotNet)) {
        $env:DOTNET_ROOT = Split-Path -Parent $dotnetCommand.Source
    }
    $env:ConnectionStrings__RepairShop = "Server=$SqlServer;Database=$Database;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
    $env:Bootstrap__Email = $ManagerEmail
    $env:Bootstrap__Password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($passwordBuffer)
    & $dotnetCommand.Source run --project src/RepairShop.Web --no-launch-profile -- --setup-db
    if ($LASTEXITCODE -ne 0) { throw "Database setup failed (exit code $LASTEXITCODE)." }
}
finally {
    $env:ConnectionStrings__RepairShop = $previous.Connection
    $env:Bootstrap__Email = $previous.Email
    $env:Bootstrap__Password = $previous.Password
    $env:DOTNET_ROOT = $previous.DotNetRoot
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($passwordBuffer)
    $password.Dispose()
    Pop-Location
}

if ($SeedDemo) {
    $demo = Join-Path $repository 'database/02-demo-data.sql'
    & $sqlcmd.Source -S $SqlServer -d $Database -E -C -f 65001 -b -i $demo
    if ($LASTEXITCODE -ne 0) { throw "Demo data setup failed (exit code $LASTEXITCODE)." }
}
