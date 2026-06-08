param(
    [string]$MysqlPath = "mysql",
    [string]$User = "root",
    [string]$HostName = "localhost",
    [string]$Port = "3306"
)

$schemaPath = Join-Path $PSScriptRoot "..\database\schema.sql"
Get-Content -Raw -LiteralPath $schemaPath | & $MysqlPath -h $HostName -P $Port -u $User -p
