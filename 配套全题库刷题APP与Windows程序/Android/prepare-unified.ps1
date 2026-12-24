[CmdletBinding()]
param([Parameter(Mandatory)][string]$Manifest,[Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$ExpectedSha256,[string]$AssetDir=(Join-Path $PSScriptRoot 'final-assets'),[int]$ExpectedQuestions,[int]$ExpectedPapers)
$ErrorActionPreference='Stop'
$python=Get-Command python -ErrorAction Stop
$args=@((Join-Path $PSScriptRoot 'prepare-unified.py'),'--manifest',$Manifest,'--expected-sha256',$ExpectedSha256,'--asset-dir',$AssetDir)
if($ExpectedQuestions -gt 0){$args+=@('--expected-questions',$ExpectedQuestions)}
if($ExpectedPapers -gt 0){$args+=@('--expected-papers',$ExpectedPapers)}
& $python.Source @args
if($LASTEXITCODE){throw "Unified asset preparation failed ($LASTEXITCODE)"}
