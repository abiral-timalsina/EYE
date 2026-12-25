param(
    [string]$SourceDir = "C:\Users\ABIRAL\Documents\payloads-src",
    [string]$DataDir = "C:\Eye\Data"
)

$targetDataDir = Join-Path (Get-Location) "src\Eye\Data"
if (!(Test-Path $targetDataDir)) {
    New-Item -ItemType Directory -Force -Path $targetDataDir | Out-Null
}

Write-Host "=== Payload Extractor ==="
Write-Host "Source: $SourceDir"
Write-Host "Output: $targetDataDir"
Write-Host ""

# Copy License
$licenseSrc = Join-Path $SourceDir "LICENSE"
$licenseDst = Join-Path $targetDataDir "PAYLOADS-LICENSE.txt"
if (Test-Path $licenseSrc) {
    Copy-Item $licenseSrc $licenseDst -Force
    Write-Host "Copied LICENSE to ${licenseDst}`n"
} else {
    Write-Warning "LICENSE not found at $licenseSrc"
}

# Get top-level directories (exclude .git, .github, etc.)
$topDirs = Get-ChildItem -Path $SourceDir -Directory |
    Where-Object {
        $_.Name -notmatch "^(\.git|\.github|LICENSE|CONTRIBUTING|README|DISCLAIMER)" -and
        $_.Name -notmatch "^_"
    } |
    Select-Object -ExpandProperty Name

Write-Host "Found $($topDirs.Count) top-level categories:`n$($topDirs -join ", ")`n"

# We'll process every folder that has .md files; if a folder has NO .md files, we'll skip it and log why.
$resultList = @()
$skipped = @()

foreach ($dirName in $topDirs) {
    $folderPath = Join-Path $SourceDir $dirName

    # Find .md files in this folder (non-recursive to top of folder)
    $mdFiles = Get-ChildItem -Path $folderPath -File -Filter "*.md"

    if ($mdFiles.Count -eq 0) {
        # No .md files — skip and report why
        $reason = "No .md markdown files found in folder"
        $skipped += "${dirName}: $reason"
        Write-Host "⊘ SKIPPED '${dirName}': $reason"
        continue
    }

    # Extract payloads from code blocks in .md files
    $allPayloads = [System.Collections.Generic.List[string]]::new()

    foreach ($mdFile in $mdFiles) {
        try {
            $content = Get-Content -Path $mdFile.FullName -Raw -ErrorAction Stop

            # Match markdown code blocks: ``` ... ```
            # The regex matches opening ``` possibly with language identifier,
            # then captures everything until the closing ```.
            $matches = [System.Text.RegularExpressions.Regex]::Matches($content, '```(?:\w+\r?\n)?([\s\S]*?)```')

            foreach ($m in $matches) {
                $blockContent = $m.Groups[1].Value
                $blockLines = $blockContent -split '\r?\n'
                foreach ($line in $blockLines) {
                    $trimmed = $line.Trim()
                    # Skip empty lines, comments, and lines that are too long (likely not payloads)
                    if ($trimmed -eq "" -or $trimmed.StartsWith("#") -or $trimmed.StartsWith("//")) {
                        continue
                    }
                    # Payloads should be reasonably short strings (SQL injection strings, XSS payloads etc.)
                    if ($trimmed.Length -gt 200) {
                        continue
                    }
                    if (!$allPayloads.Contains($trimmed)) {
                        $allPayloads.Add($trimmed)
                    }
                }
            }
        } catch {
            Write-Warning "Error reading $($mdFile.FullName): $_"
        }
    }

    $payloadArray = $allPayloads | Select-Object -Unique

    # If no payloads were extracted from code blocks, try extracting from the whole file line-by-line
    if ($payloadArray.Count -eq 0) {
        try {
            $lines = Get-Content -Path ($mdFiles[0].FullName) -ErrorAction Stop
            foreach ($line in $lines) {
                $trimmed = $line.Trim()
                if ($trimmed -ne "" -and !$trimmed.StartsWith("#") -and !$trimmed.StartsWith("//") -and $trimmed.Length -lt 200) {
                    if (!$allPayloads.Contains($trimmed)) {
                        $allPayloads.Add($trimmed)
                    }
                }
            }
            $payloadArray = $allPayloads | Select-Object -Unique
        } catch {
            Write-Warning "Could not extract lines from ${dirName}"
        }
    }

    $resultList += [PSCustomObject]@{
        category = $dirName
        title    = $dirName
        payloads = $payloadArray
    }

    Write-Host "✓ '${dirName}': $($payloadArray.Count) payloads extracted"
}

# Build output JSON
$jsonOutput = $resultList | ConvertTo-Json -Depth 6
$jsonPath = Join-Path $targetDataDir "payloads.json"
Set-Content -Path $jsonPath -Value $jsonOutput -Encoding UTF8

Write-Host "`n=== Summary ==="
Write-Host "Total categories extracted: $($resultList.Count)"
Write-Host "Total payloads across all categories: $($resultList | Measure-Object -Property payloads -Sum | ForEach-Object { $_.Sum })"
Write-Host "Categories skipped (no .md files): $($skipped.Count)"
if ($skipped.Count -gt 0) {
    Write-Host "Skipped details:"
    $skipped | ForEach-Object { Write-Host "  - $_" }
}
Write-Host "`nDone! Output: ${jsonPath}"
