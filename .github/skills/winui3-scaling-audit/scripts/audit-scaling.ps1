[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateNotNullOrEmpty()]
    [string]$Path = ".",

    [ValidateSet("Text", "Json")]
    [string]$Format = "Text",

    [string]$OutputPath,

    [string]$BaselinePath,

    [string]$WriteBaselinePath,

    [ValidateSet("None", "Critical", "High", "Medium", "Low", "Informational")]
    [string]$FailOnSeverity = "None",

    [switch]$IncludeGenerated,

    [switch]$IncludeTests
)

$ErrorActionPreference = "Stop"

# WinUI 3 Responsive Layout, Theme, and DPI source audit.
# Requirements: Windows PowerShell 5.1+ or PowerShell 7+.
# This is a source scanner; it does not replace compilation or runtime testing.

$script:Findings = [System.Collections.Generic.List[object]]::new()
$script:Diagnostics = [System.Collections.Generic.List[object]]::new()
$script:FingerprintOccurrences = @{}
$script:SeverityRank = @{
    Critical      = 0
    High          = 1
    Medium        = 2
    Low           = 3
    Informational = 4
}

function Get-RelativePath {
    param([string]$FullName)

    $relative = $FullName.Substring($script:Root.Length)
    return $relative.TrimStart([char[]]@([char]92, [char]47))
}

function Add-Diagnostic {
    param(
        [string]$File,
        [string]$Message,
        [string]$Kind = "Warning"
    )

    $relative = if ($File) { Get-RelativePath -FullName $File } else { "" }
    $script:Diagnostics.Add([PSCustomObject]@{
        Kind    = $Kind
        File    = $relative
        Message = $Message
    })
}

function Add-Finding {
    param(
        [string]$File,
        [int]$Line,
        [string]$Rule,
        [string]$Severity,
        [string]$Category,
        [string]$Message,
        [string]$Recommendation,
        [string]$Source,
        [string]$Identity
    )

    $relative = Get-RelativePath -FullName $File
    $snippet = ($Source -replace '\s+', ' ').Trim()
    if ($snippet.Length -gt 200) {
        $snippet = $snippet.Substring(0, 200) + "..."
    }

    # Identity intentionally excludes line number so baseline matching survives
    # unrelated edits above a finding. Repeated identical findings are counted.
    $identityText = if ($Identity) { $Identity } else { $snippet }
    $fingerprintInput = "$relative|$Rule|$identityText"
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($fingerprintInput)
        $hash = [System.BitConverter]::ToString($sha.ComputeHash($bytes)).Replace("-", "").ToLowerInvariant()
    }
    finally {
        $sha.Dispose()
    }

    if ($script:FingerprintOccurrences.ContainsKey($hash)) {
        $script:FingerprintOccurrences[$hash]++
    }
    else {
        $script:FingerprintOccurrences[$hash] = 1
    }

    $fingerprint = "$hash#$($script:FingerprintOccurrences[$hash])"

    $script:Findings.Add([PSCustomObject]@{
        File           = $relative
        Line           = $Line
        Rule           = $Rule
        Severity       = $Severity
        Category       = $Category
        Message        = $Message
        Recommendation = $Recommendation
        Source         = $snippet
        Fingerprint    = $fingerprint
    })
}

function Test-OnFourPixelGrid {
    param([double]$Value)

    $nearest = [math]::Round($Value / 4.0) * 4.0
    return ([math]::Abs($Value - $nearest) -lt 0.000001)
}

function Test-NumericLiteral {
    param([string]$Value)

    $number = 0.0
    return [double]::TryParse(
        $Value,
        [System.Globalization.NumberStyles]::Float,
        [System.Globalization.CultureInfo]::InvariantCulture,
        [ref]$number
    )
}

function Test-ThicknessGridViolation {
    param([string]$Value)

    # Thickness supports one, two, or four numeric components. Bindings,
    # resource references, units, and expressions are intentionally skipped.
    if ([string]::IsNullOrWhiteSpace($Value)) { return $false }
    if ($Value -match '[{}A-Za-z]') { return $false }

    $parts = @($Value.Trim() -split '[,\s]+' | Where-Object { $_ -ne "" })
    if ($parts.Count -notin @(1, 2, 4)) { return $false }

    foreach ($part in $parts) {
        if (-not (Test-NumericLiteral -Value $part)) { return $false }
        $number = [double]::Parse(
            $part,
            [System.Globalization.NumberStyles]::Float,
            [System.Globalization.CultureInfo]::InvariantCulture
        )
        if (-not (Test-OnFourPixelGrid -Value $number)) { return $true }
    }

    return $false
}

function Get-LineNumberAtOffset {
    param(
        [string]$Content,
        [int]$Offset
    )

    if ($Offset -le 0) { return 1 }
    $prefix = $Content.Substring(0, [math]::Min($Offset, $Content.Length))
    return ([regex]::Matches($prefix, "`n").Count + 1)
}

function Get-LineTextAtOffset {
    param(
        [string]$Content,
        [int]$Offset
    )

    $start = $Content.LastIndexOf("`n", [math]::Max(0, $Offset - 1)) + 1
    $end = $Content.IndexOf("`n", $Offset)
    if ($end -lt 0) { $end = $Content.Length }
    if ($end -lt $start) { return "" }

    return $Content.Substring($start, $end - $start).TrimEnd("`r")
}

function ConvertTo-CSharpCodeOnly {
    param([string]$Content)

    # Mask string/character literals first, then comments. Newlines and offsets
    # are preserved so findings can still point to their original line.
    $literalPattern = '(?s)(?:\$@|@\$|@)"(?:""|[^"])*"|\$*"{3,}.*?"{3,}|(?:\$)?"(?:\\.|[^"\\])*"|''(?:\\.|[^''\\])*'''
    $commentPattern = '(?s)/\*.*?\*/|//[^\r\n]*'

    $maskEvaluator = [System.Text.RegularExpressions.MatchEvaluator]{
        param($match)
        return [regex]::Replace($match.Value, '[^\r\n]', ' ')
    }

    $code = [regex]::Replace($Content, $literalPattern, $maskEvaluator)
    $code = [regex]::Replace($code, $commentPattern, $maskEvaluator)
    return $code
}

function Add-XamlAttributeFinding {
    param(
        [System.IO.FileInfo]$File,
        [int]$Line,
        [string]$ElementPath,
        [string]$AttributeName,
        [string]$Value,
        [string]$Source
    )

    # Setter properties can be qualified (for example, Grid.Width).
    $effectiveAttributeName = ($AttributeName -split '\.')[-1]

    if ($effectiveAttributeName -eq "FontSize" -and (Test-NumericLiteral -Value $Value)) {
        Add-Finding $File.FullName $Line "XAML numeric FontSize" "Low" "Typography" `
            "FontSize is assigned a numeric value directly in XAML." `
            "Check consistency with the app's typography scale and verify that text containers can accommodate the rendered text. A numeric FontSize is not automatically a DPI defect." `
            $Source "$ElementPath|$AttributeName|$Value"
    }
    elseif ($effectiveAttributeName -in @("Width", "Height") -and (Test-NumericLiteral -Value $Value)) {
        Add-Finding $File.FullName $Line "XAML fixed $effectiveAttributeName" "Medium" "ResponsiveLayout" `
            "$effectiveAttributeName has a fixed numeric effective-pixel value." `
            "Review the parent layout and narrow-window behavior. Fixed dimensions can be intentional for icons, compact controls, and grid columns; they are not inherently DPI defects." `
            $Source "$ElementPath|$AttributeName|$Value"
    }
    elseif ($effectiveAttributeName -in @("MinWidth", "MaxWidth", "MinHeight", "MaxHeight") -and (Test-NumericLiteral -Value $Value)) {
        Add-Finding $File.FullName $Line "XAML dimension constraint: $effectiveAttributeName" "Informational" "ResponsiveLayout" `
            "$effectiveAttributeName has a fixed numeric constraint." `
            "Confirm that the constraint still permits the UI to fit at the minimum supported window size." `
            $Source "$ElementPath|$AttributeName|$Value"
    }
    elseif ($effectiveAttributeName -in @("Margin", "Padding") -and (Test-ThicknessGridViolation -Value $Value)) {
        Add-Finding $File.FullName $Line "XAML $effectiveAttributeName outside 4 epx grid" "Informational" "Spacing" `
            "$effectiveAttributeName contains one or more numeric values outside the configured 4 epx spacing convention." `
            "Review against the application's spacing tokens. The 4 epx grid is a design convention, not a WinUI framework requirement." `
            $Source "$ElementPath|$AttributeName|$Value"
    }
    elseif ($effectiveAttributeName -in @("Spacing", "RowSpacing", "ColumnSpacing") -and (Test-NumericLiteral -Value $Value)) {
        $number = [double]::Parse(
            $Value,
            [System.Globalization.NumberStyles]::Float,
            [System.Globalization.CultureInfo]::InvariantCulture
        )
        if (-not (Test-OnFourPixelGrid -Value $number)) {
            Add-Finding $File.FullName $Line "XAML $effectiveAttributeName outside 4 epx grid" "Informational" "Spacing" `
                "$effectiveAttributeName uses $Value epx, outside the configured 4 epx spacing convention." `
                "Review against the application's spacing tokens. The 4 epx grid is a design convention, not a WinUI framework requirement." `
                $Source "$ElementPath|$AttributeName|$Value"
        }
    }

    if (
        $effectiveAttributeName -match '(?i)^(Color|Background|Foreground|BorderBrush|Fill|Stroke|SelectionHighlightColor|CaretBrush)$' -and
        $Value -match '^#(?:[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$'
    ) {
        Add-Finding $File.FullName $Line "XAML literal hexadecimal color" "Medium" "Theming" `
            "A hexadecimal color is assigned directly to a color or brush-related property." `
            "Prefer semantic theme resources where the color should adapt to Light, Dark, and contrast themes. Keep intentional brand, chart, illustration, and status colors when justified." `
            $Source "$ElementPath|$AttributeName|$Value"
    }
}

function Invoke-XamlScan {
    param([System.IO.FileInfo]$File)

    $settings = [System.Xml.XmlReaderSettings]::new()
    $settings.DtdProcessing = [System.Xml.DtdProcessing]::Ignore
    $settings.XmlResolver = $null
    $settings.IgnoreComments = $true
    $settings.IgnoreWhitespace = $true

    $reader = $null
    $elementStack = [System.Collections.Generic.List[string]]::new()

    try {
        $reader = [System.Xml.XmlReader]::Create($File.FullName, $settings)

        while ($reader.Read()) {
            if ($reader.NodeType -eq [System.Xml.XmlNodeType]::Element) {
                $elementName = $reader.LocalName
                $attributes = [System.Collections.Generic.List[object]]::new()
                $attributeMap = @{}

                if ($reader.HasAttributes) {
                    while ($reader.MoveToNextAttribute()) {
                        if ($reader.Name -eq "xmlns" -or $reader.Prefix -eq "xmlns") {
                            continue
                        }

                        $attributeLine = 1
                        if ($reader -is [System.Xml.IXmlLineInfo] -and $reader.HasLineInfo()) {
                            $attributeLine = $reader.LineNumber
                        }

                        $record = [PSCustomObject]@{
                            Name  = $reader.LocalName
                            Value = $reader.Value
                            Line  = $attributeLine
                        }
                        $attributes.Add($record)
                        $attributeMap[$reader.Name] = $reader.Value
                        $attributeMap[$reader.LocalName] = $reader.Value
                    }
                    $reader.MoveToElement() | Out-Null
                }

                # Interpret common Style Setter syntax as the property it sets.
                if (
                    $elementName -eq "Setter" -and
                    $attributeMap.ContainsKey("Property") -and
                    $attributeMap.ContainsKey("Value")
                ) {
                    $targetProperty = [string]$attributeMap["Property"]
                    $targetValue = [string]$attributeMap["Value"]
                    $valueLine = 1
                    foreach ($record in $attributes) {
                        if ($record.Name -eq "Value") {
                            $valueLine = $record.Line
                            break
                        }
                    }
                    $attributes.Add([PSCustomObject]@{
                        Name  = $targetProperty
                        Value = $targetValue
                        Line  = $valueLine
                    })
                }

                $pathParts = @($elementStack.ToArray()) + $elementName
                $elementPath = "/" + ($pathParts -join "/")
                $elementNameAttribute = $null
                foreach ($key in @("x:Name", "Name")) {
                    if ($attributeMap.ContainsKey($key)) {
                        $elementNameAttribute = [string]$attributeMap[$key]
                        break
                    }
                }
                if ($elementNameAttribute) {
                    $elementPath += "[@Name='$elementNameAttribute']"
                }

                foreach ($attribute in $attributes) {
                    $source = "<$elementName $($attribute.Name)=`"$($attribute.Value)`">"
                    Add-XamlAttributeFinding `
                        -File $File `
                        -Line $attribute.Line `
                        -ElementPath $elementPath `
                        -AttributeName $attribute.Name `
                        -Value ([string]$attribute.Value) `
                        -Source $source
                }

                if (-not $reader.IsEmptyElement) {
                    $elementStack.Add($elementName)
                }
            }
            elseif ($reader.NodeType -eq [System.Xml.XmlNodeType]::EndElement) {
                if ($elementStack.Count -gt 0) {
                    $elementStack.RemoveAt($elementStack.Count - 1)
                }
            }
        }
    }
    catch {
        Add-Diagnostic -File $File.FullName -Kind "XamlParseError" -Message "XAML could not be parsed as well-formed XML; file was not fully audited. $($_.Exception.Message)"
    }
    finally {
        if ($reader) { $reader.Dispose() }
    }
}

function Invoke-CSharpScan {
    param([System.IO.FileInfo]$File)

    try {
        $content = [System.IO.File]::ReadAllText($File.FullName)
    }
    catch {
        Add-Diagnostic -File $File.FullName -Kind "ReadError" -Message "Could not read C# file. $($_.Exception.Message)"
        return
    }

    $code = ConvertTo-CSharpCodeOnly -Content $content

    $checks = @(
        @{
            Pattern = '\bDisplayInformation\s*\.\s*GetForCurrentView\s*\('
            Rule = 'DisplayInformation.GetForCurrentView'
            Severity = 'High'
            Category = 'DPI'
            Message = 'DisplayInformation.GetForCurrentView() is a UWP view API that throws in WinUI 3 desktop apps.'
            Recommendation = 'For an element-specific XAML scale, use that element''s XamlRoot.RasterizationScale and subscribe to XamlRoot.Changed when reacting to scale changes. Use the appropriate interop API only when DisplayInformation-specific functionality is genuinely required.'
        },
        @{
            Pattern = '\bWindow\s*\.\s*Current\b'
            Rule = 'Window.Current migration pattern'
            Severity = 'High'
            Category = 'WinUI3Compatibility'
            Message = 'Window.Current is a UWP pattern and is not supported as the current-window mechanism in WinUI 3 desktop apps.'
            Recommendation = 'Use the actual Microsoft.UI.Xaml.Window instance. If the app needs a main-window reference, expose and manage that instance explicitly in the app architecture.'
        }
    )

    foreach ($check in $checks) {
        foreach ($match in [regex]::Matches($code, $check.Pattern)) {
            $line = Get-LineNumberAtOffset -Content $content -Offset $match.Index
            $source = Get-LineTextAtOffset -Content $content -Offset $match.Index
            Add-Finding $File.FullName $line $check.Rule $check.Severity $check.Category `
                $check.Message $check.Recommendation $source $match.Value
        }
    }

    # Numeric assignments are review candidates. The scanner cannot infer
    # whether the receiver is a XAML element or a non-UI object.
    $dimensionPattern = '(?i)\b(FontSize|Width|Height)\s*=\s*(-?\d+(?:\.\d+)?)\s*;'
    foreach ($match in [regex]::Matches($code, $dimensionPattern)) {
        $property = $match.Groups[1].Value
        $value = $match.Groups[2].Value
        $line = Get-LineNumberAtOffset -Content $content -Offset $match.Index
        $source = Get-LineTextAtOffset -Content $content -Offset $match.Index
        $severity = if ($property -eq "FontSize") { "Low" } else { "Medium" }
        $category = if ($property -eq "FontSize") { "Typography" } else { "ResponsiveLayout" }
        $recommendation = if ($property -eq "FontSize") {
            "Check consistency with shared typography resources and verify text fit; a numeric font size is not automatically a DPI defect."
        }
        else {
            "Review the control's parent layout and resizing behavior. Fixed effective-pixel dimensions can be intentional and are not automatically DPI defects."
        }
        Add-Finding $File.FullName $line "C# numeric $property assignment" $severity $category `
            "A numeric $property assignment appears in C# (receiver type is not inferred)." `
            $recommendation $source "$property=$value"
    }

    # Thickness constructors: only plain numeric 1- or 4-value forms are checked.
    $thicknessPattern = '(?i)\bnew\s+Thickness\s*\(\s*([^)]*)\)'
    foreach ($match in [regex]::Matches($code, $thicknessPattern)) {
        $arguments = $match.Groups[1].Value.Trim()
        if ($arguments -match '[A-Za-z{}]') { continue }
        $parts = @($arguments -split '\s*,\s*' | Where-Object { $_ -ne "" })
        if ($parts.Count -notin @(1, 4)) { continue }

        $bad = $false
        $numericParts = [System.Collections.Generic.List[string]]::new()
        foreach ($part in $parts) {
            if (-not (Test-NumericLiteral -Value $part)) {
                $numericParts.Clear()
                break
            }
            $number = [double]::Parse(
                $part,
                [System.Globalization.NumberStyles]::Float,
                [System.Globalization.CultureInfo]::InvariantCulture
            )
            $numericParts.Add($part)
            if (-not (Test-OnFourPixelGrid -Value $number)) { $bad = $true }
        }

        if ($numericParts.Count -eq $parts.Count -and $bad) {
            $line = Get-LineNumberAtOffset -Content $content -Offset $match.Index
            $source = Get-LineTextAtOffset -Content $content -Offset $match.Index
            Add-Finding $File.FullName $line "C# Thickness outside 4 epx grid" "Informational" "Spacing" `
                "A numeric Thickness constructor contains values outside the configured 4 epx spacing convention." `
                "Review against the application's spacing tokens. The 4 epx grid is a design convention, not a WinUI framework requirement." `
                $source $match.Value
        }
    }

    # C# gap assignments; only plain numeric assignments are evaluated.
    $gapPattern = '(?i)\b(Spacing|RowSpacing|ColumnSpacing)\s*=\s*(-?\d+(?:\.\d+)?)\s*;'
    foreach ($match in [regex]::Matches($code, $gapPattern)) {
        $property = $match.Groups[1].Value
        $value = $match.Groups[2].Value
        $number = [double]::Parse(
            $value,
            [System.Globalization.NumberStyles]::Float,
            [System.Globalization.CultureInfo]::InvariantCulture
        )
        if (-not (Test-OnFourPixelGrid -Value $number)) {
            $line = Get-LineNumberAtOffset -Content $content -Offset $match.Index
            $source = Get-LineTextAtOffset -Content $content -Offset $match.Index
            Add-Finding $File.FullName $line "C# $property outside 4 epx grid" "Informational" "Spacing" `
                "$property uses $value epx, outside the configured 4 epx spacing convention." `
                "Review against the application's spacing tokens. The 4 epx grid is a design convention, not a WinUI framework requirement." `
                $source "$property=$value"
        }
    }

    # Construction of explicit ARGB/RGB values is a manual theme review candidate.
    $colorPattern = '(?i)\b(?:Color|ColorHelper)\s*\.\s*From(?:A|R)gb\s*\('
    foreach ($match in [regex]::Matches($code, $colorPattern)) {
        $line = Get-LineNumberAtOffset -Content $content -Offset $match.Index
        $source = Get-LineTextAtOffset -Content $content -Offset $match.Index
        Add-Finding $File.FullName $line "C# explicit color construction" "Medium" "Theming" `
            "An explicit RGB/ARGB color is constructed in C#." `
            "Use a semantic theme-aware brush when the color should respond to theme or contrast changes. Preserve intentional status, branding, chart, and illustration colors." `
            $source $match.Value
    }
}

# -----------------------------------------------------------------------------
# Resolve and validate root
# -----------------------------------------------------------------------------

try {
    if (-not (Test-Path -LiteralPath $Path -PathType Container)) {
        throw "Directory not found: $Path"
    }
    $resolvedRoot = (Resolve-Path -LiteralPath $Path).ProviderPath
    $filesystemRoot = [System.IO.Path]::GetPathRoot($resolvedRoot)
    if ($resolvedRoot -eq $filesystemRoot) {
        # Preserve C:\ or /; trimming a filesystem root would break relative paths.
        $script:Root = $resolvedRoot
    }
    else {
        $script:Root = $resolvedRoot.TrimEnd([char[]]@([char]92, [char]47))
    }
}
catch {
    Write-Error $_
    exit 1
}

# -----------------------------------------------------------------------------
# Discover files. Directory exclusions are segment-based, not separator-based.
# -----------------------------------------------------------------------------

try {
    $candidateFiles = @(
        Get-ChildItem -LiteralPath $script:Root -Recurse -File -ErrorAction Stop |
        Where-Object { $_.Extension -in @(".xaml", ".cs") }
    )
}
catch {
    Write-Error "File discovery failed: $($_.Exception.Message)"
    exit 1
}

$files = [System.Collections.Generic.List[System.IO.FileInfo]]::new()
$excludedDirectoryNames = @(
    "bin", "obj", ".git", ".vs", "packages", "TestResults", "node_modules", "artifacts"
)

foreach ($file in $candidateFiles) {
    $relative = Get-RelativePath -FullName $file.FullName
    $segments = @($relative -split '[\\/]')

    $isExcludedDirectory = $false
    foreach ($segment in $segments) {
        if ($segment -in $excludedDirectoryNames) {
            $isExcludedDirectory = $true
            break
        }
    }

    if ($isExcludedDirectory) { continue }

    if (-not $IncludeGenerated) {
        if ($segments -contains "Generated" -or $segments -contains "GeneratedFiles") { continue }
        if ($file.Name -match '(?i)(\.g(\.i)?|\.designer)\.cs$') { continue }
    }

    if (-not $IncludeTests) {
        if ($relative -match '(?i)(^|[\\/])(?:tests?|unittests?|integrationtests?)([\\/]|$)') { continue }
        if ($relative -match '(?i)(^|[\\/])[^\\/]+\.Tests?([\\/]|$)') { continue }
    }

    $files.Add($file)
}

# -----------------------------------------------------------------------------
# Scan files
# -----------------------------------------------------------------------------

foreach ($file in $files) {
    if ($file.Extension -ieq ".xaml") {
        Invoke-XamlScan -File $file
    }
    elseif ($file.Extension -ieq ".cs") {
        Invoke-CSharpScan -File $file
    }
}

# -----------------------------------------------------------------------------
# Baseline comparison (multiset-aware; fingerprints do not include line number)
# -----------------------------------------------------------------------------

$baselineFindings = @()
if ($BaselinePath) {
    if (-not (Test-Path -LiteralPath $BaselinePath -PathType Leaf)) {
        Write-Error "Baseline file not found: $BaselinePath"
        exit 1
    }

    try {
        $baselineObject = Get-Content -LiteralPath $BaselinePath -Raw | ConvertFrom-Json
        if ($null -eq $baselineObject -or -not ($baselineObject.PSObject.Properties.Name -contains "Findings")) {
            throw "The JSON does not contain a Findings property."
        }
        $baselineFindings = @($baselineObject.Findings)
    }
    catch {
        Write-Error "Could not read baseline JSON: $($_.Exception.Message)"
        exit 1
    }
}

$baselineCounts = @{}
foreach ($finding in $baselineFindings) {
    $key = [string]$finding.Fingerprint
    if (-not $baselineCounts.ContainsKey($key)) { $baselineCounts[$key] = 0 }
    $baselineCounts[$key]++
}

$newFindings = [System.Collections.Generic.List[object]]::new()
foreach ($finding in $script:Findings) {
    $key = [string]$finding.Fingerprint
    if ($baselineCounts.ContainsKey($key) -and $baselineCounts[$key] -gt 0) {
        $baselineCounts[$key]--
    }
    else {
        $newFindings.Add($finding)
    }
}

$resolvedFindings = 0
foreach ($key in $baselineCounts.Keys) {
    $resolvedFindings += [int]$baselineCounts[$key]
}

# -----------------------------------------------------------------------------
# Summary
# -----------------------------------------------------------------------------

$severityCounts = [ordered]@{}
foreach ($severity in @("Critical", "High", "Medium", "Low", "Informational")) {
    $severityCounts[$severity] = @(
        $script:Findings | Where-Object { $_.Severity -eq $severity }
    ).Count
}

$ruleCounts = [ordered]@{}
foreach ($group in ($script:Findings | Group-Object Rule | Sort-Object Name)) {
    $ruleCounts[$group.Name] = $group.Count
}

$summary = [PSCustomObject]@{
    SchemaVersion     = 1
    GeneratedAt       = (Get-Date).ToString("o")
    Root              = $script:Root
    FilesDiscovered   = $candidateFiles.Count
    FilesScanned      = $files.Count
    TotalFindings     = $script:Findings.Count
    NewFindings       = if ($BaselinePath) { $newFindings.Count } else { $null }
    ResolvedFindings  = if ($BaselinePath) { $resolvedFindings } else { $null }
    ParseOrReadErrors = @($script:Diagnostics | Where-Object { $_.Kind -in @("XamlParseError", "ReadError") }).Count
    SeverityCounts    = $severityCounts
    RuleCounts        = $ruleCounts
    Diagnostics       = @($script:Diagnostics)
    Findings          = @($script:Findings)
}

$jsonOutput = $summary | ConvertTo-Json -Depth 12

# Save requested reports. Parent directories are created when necessary.
foreach ($destination in @($OutputPath, $WriteBaselinePath)) {
    if (-not [string]::IsNullOrWhiteSpace($destination)) {
        try {
            $parent = Split-Path -Parent $destination
            if ($parent -and -not (Test-Path -LiteralPath $parent)) {
                New-Item -ItemType Directory -Path $parent -Force | Out-Null
            }
            Set-Content -LiteralPath $destination -Value $jsonOutput -Encoding UTF8
        }
        catch {
            Write-Error "Could not write report '$destination': $($_.Exception.Message)"
            exit 1
        }
    }
}

if ($Format -eq "Json") {
    if (-not $OutputPath) {
        Write-Output $jsonOutput
    }
}
else {
    Write-Output ""
    Write-Output "============================================================"
    Write-Output " WINUI 3 RESPONSIVE LAYOUT / THEME / DPI AUDIT"
    Write-Output "============================================================"
    Write-Output "Root:             $($summary.Root)"
    Write-Output "Files discovered: $($summary.FilesDiscovered)"
    Write-Output "Files scanned:    $($summary.FilesScanned)"
    Write-Output "Total findings:   $($summary.TotalFindings)"

    if ($BaselinePath) {
        Write-Output "New findings:     $($summary.NewFindings)"
        Write-Output "Resolved findings:$($summary.ResolvedFindings)"
    }

    Write-Output "Parse/read errors:$($summary.ParseOrReadErrors)"
    Write-Output ""
    Write-Output "SEVERITY SUMMARY"
    foreach ($severity in @("Critical", "High", "Medium", "Low", "Informational")) {
        Write-Output ("{0,-16} {1}" -f $severity, $severityCounts[$severity])
    }

    foreach ($group in ($script:Findings | Group-Object Rule | Sort-Object Name)) {
        Write-Output ""
        Write-Output "--- $($group.Name) ($($group.Count)) ---"
        foreach ($finding in ($group.Group | Sort-Object File, Line)) {
            Write-Output "[$($finding.Severity)] $($finding.File):$($finding.Line)"
            Write-Output "  $($finding.Message)"
            Write-Output "  Recommendation: $($finding.Recommendation)"
            Write-Output "  Source: $($finding.Source)"
        }
    }

    if ($script:Diagnostics.Count -gt 0) {
        Write-Output ""
        Write-Output "SCAN DIAGNOSTICS"
        foreach ($diagnostic in $script:Diagnostics) {
            $where = if ($diagnostic.File) { $diagnostic.File } else { "<repository>" }
            Write-Output "[$($diagnostic.Kind)] $where - $($diagnostic.Message)"
        }
    }

    if ($script:Findings.Count -eq 0) {
        Write-Output ""
        Write-Output "No source patterns were flagged. This is not proof of runtime scaling correctness."
    }

    if ($OutputPath) { Write-Output "JSON report:      $OutputPath" }
    if ($WriteBaselinePath) { Write-Output "Baseline written: $WriteBaselinePath" }
    Write-Output "============================================================"
}

# A malformed/unreadable source file makes the scan incomplete: exit 1.
if ($summary.ParseOrReadErrors -gt 0) {
    exit 1
}

# With a baseline, CI gating applies to new findings only. Without a baseline,
# it applies to all findings. Informational findings are the lowest severity.
if ($FailOnSeverity -ne "None") {
    $gateSet = if ($BaselinePath) { @($newFindings) } else { @($script:Findings) }
    $threshold = $script:SeverityRank[$FailOnSeverity]
    $blocking = @($gateSet | Where-Object {
        $script:SeverityRank[$_.Severity] -le $threshold
    })

    if ($blocking.Count -gt 0) {
        exit 2
    }
}

exit 0
