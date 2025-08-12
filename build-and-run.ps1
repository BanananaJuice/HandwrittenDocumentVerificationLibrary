# Build and Run PDF Document Extraction Tool
# This script builds the application and provides setup instructions

Write-Host "PDF Document Extraction Tool - Build and Run Script" -ForegroundColor Green
Write-Host "=============================================" -ForegroundColor Green
Write-Host ""

# Check if input.pdf exists
if (-not (Test-Path "input.pdf")) {
    Write-Host "WARNING: input.pdf not found!" -ForegroundColor Yellow
    Write-Host "Please place your PDF file in this directory and name it 'input.pdf'" -ForegroundColor Yellow
    Write-Host ""
}

# Restore packages
Write-Host "Restoring NuGet packages..." -ForegroundColor Blue
dotnet restore

if ($LASTEXITCODE -ne 0) {
    Write-Host "Package restore failed!" -ForegroundColor Red
    exit 1
}

# Build the application
Write-Host "Building application..." -ForegroundColor Blue
dotnet build

if ($LASTEXITCODE -ne 0) {
    Write-Host "Build failed!" -ForegroundColor Red
    exit 1
}

Write-Host "Build successful!" -ForegroundColor Green
Write-Host ""

# Check if all requirements are met
if (Test-Path "input.pdf") {
    Write-Host "All requirements met. Running application..." -ForegroundColor Green
    Write-Host ""
    dotnet run
} else {
    Write-Host "Please add your PDF file as 'input.pdf' before running." -ForegroundColor Yellow
    Write-Host "To run manually after adding the PDF: dotnet run" -ForegroundColor Cyan
}

Write-Host ""
Write-Host "Press any key to exit..."
$null = $Host.UI.RawUI.ReadKey("NoEcho,IncludeKeyDown")
