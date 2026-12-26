param(
    [string]$OutputPath = "Content",
    [string]$LegacyTag = "v0.8.5"
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

function Get-LegacyFile([string]$path) {
    $text = git show "${LegacyTag}:Content/$path"
    if ($LASTEXITCODE -ne 0) { throw "Unable to read ${LegacyTag}:Content/$path" }
    return ($text -join "`n")
}

function ConvertFrom-JsonWithComments([string]$text) {
    $clean = [regex]::Replace($text, '(?m)^\s*//.*$', '')
    return $clean | ConvertFrom-Json
}

function Write-JsonFile([string]$name, $value) {
    $path = Join-Path $OutputPath $name
    $value | ConvertTo-Json -Depth 100 | Set-Content -Path $path -Encoding UTF8
}

function Format-ActivityName([string]$slug) {
    return (($slug -split '-') | Where-Object { $_ -ne '' } | ForEach-Object {
        $_.Substring(0, 1).ToUpperInvariant() + $_.Substring(1)
    }) -join ' '
}

function ConvertTo-RankId([string]$title) {
    return ([regex]::Replace($title.Trim().ToLowerInvariant(), '[^a-z0-9]+', '-')).Trim('-')
}

function Get-StableServerId([string]$hostname) {
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($hostname.Trim().ToLowerInvariant())
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try { $hash = $sha.ComputeHash($bytes) } finally { $sha.Dispose() }
    $first = New-Object byte[] 16
    [Array]::Copy($hash, 0, $first, 0, 16)
    return ([Guid]::new($first)).ToString("D")
}

if (-not (Test-Path $OutputPath)) { New-Item -ItemType Directory -Path $OutputPath | Out-Null }

# Balance: all old values verbatim, plus analyzeDurationSeconds and startingMoney.
$legacyBalance = ConvertFrom-JsonWithComments (Get-LegacyFile "balance.json")
$currentBalance = Get-Content (Join-Path $OutputPath "balance.json") -Raw | ConvertFrom-Json
$balance = [ordered]@{}
foreach ($property in $legacyBalance.PSObject.Properties) {
    if ($property.Name -eq "_comment") { continue }
    $balance[$property.Name] = $property.Value
}
$balance["analyzeDurationSeconds"] = $currentBalance.analyzeDurationSeconds
$balance["startingMoney"] = 1000
Write-JsonFile "balance.json" ([pscustomobject]$balance)
Write-JsonFile "manifest.json" ([ordered]@{
    formatVersion = 4
    narrative = "narrative.json"
    activities = "activities.json"
    factions = "factions.json"
    augmentations = "augmentations.json"
    hardware = "hardware.json"
    balance = "balance.json"
    network = "network.json"
    programs = "programs.json"
})

# Activities.
$legacyActivities = Get-LegacyFile "activities.json" | ConvertFrom-Json
$facilities = @($legacyActivities.facilities | ForEach-Object {
    [ordered]@{
        id = $_.name
        name = (Format-ActivityName $_.name)
        kind = $_.kind
        experienceMultiplier = $_.experienceMultiplier
        costMultiplier = $_.costMultiplier
    }
})
$courses = @($legacyActivities.courses | ForEach-Object {
    $allowed = @()
    if ($null -ne $_.allowedFacilityIds) { $allowed = @($_.allowedFacilityIds) }
    [ordered]@{
        id = $_.name
        name = (Format-ActivityName $_.name)
        kind = $_.kind
        costPerSecond = $_.costPerSecond
        experiencePerSecond = $_.experiencePerSecond
        allowedFacilityIds = $allowed
    }
})
$companies = @($legacyActivities.companies | ForEach-Object {
    $company = $_
    $careers = @($company.careers | ForEach-Object {
        $career = $_
        $ranks = @($career.ranks | ForEach-Object {
            $rank = $_
            [ordered]@{
                id = (ConvertTo-RankId $rank.title)
                name = $rank.title
                salaryPerSecond = $rank.salaryPerSecond
                reputationPerSecond = $rank.reputationPerSecond
                experiencePerSecond = $rank.experiencePerSecond
                reputationWeights = $rank.reputationWeights
                reputationSkillFloor = if ($null -eq $rank.reputationSkillFloor) { 0 } else { $rank.reputationSkillFloor }
                requiredCompanyReputation = $rank.requiredReputation
                requiredSkills = $rank.requiredLevels
            }
        })
        [ordered]@{
            id = $career.name
            name = (Format-ActivityName $career.name)
            ranks = $ranks
        }
    })
    [ordered]@{
        id = $company.name
        name = (Format-ActivityName $company.name)
        careers = $careers
    }
})
$crimes = @($legacyActivities.crimes | ForEach-Object {
    [ordered]@{
        id = $_.name
        name = (Format-ActivityName $_.name)
        durationSeconds = $_.durationSeconds
        money = $_.money
        difficulty = $_.difficulty
        experience = $_.experience
        successWeights = $_.successWeights
    }
})
Write-JsonFile "activities.json" ([ordered]@{
    facilities = $facilities
    courses = $courses
    companies = $companies
    crimes = $crimes
})

# Factions.
$legacyFactions = Get-LegacyFile "factions.json" | ConvertFrom-Json
$factions = @($legacyFactions.factions | ForEach-Object {
    $faction = $_
    $skills = [ordered]@{}
    if ($null -ne $faction.requirements.skillLevels) {
        foreach ($property in $faction.requirements.skillLevels.PSObject.Properties) {
            $skills[$property.Name] = $property.Value
        }
    }
    if ($null -ne $faction.requirements.hackingLevel -and $faction.requirements.hackingLevel -gt 0) {
        $skills["hacking"] = $faction.requirements.hackingLevel
    }
    $companyReputation = [ordered]@{}
    if ($null -ne $faction.requirements.companyReputation) {
        foreach ($property in $faction.requirements.companyReputation.PSObject.Properties) {
            $companyReputation[$property.Name] = $property.Value
        }
    }
    $backdoors = @()
    if ($null -ne $faction.requirements.backdooredServers) { $backdoors = @($faction.requirements.backdooredServers) }
    $enemies = @()
    if ($null -ne $faction.enemies) { $enemies = @($faction.enemies) }
    [ordered]@{
        id = $faction.name
        name = $faction.name.Replace('-', ' ')
        description = $faction.description
        requirements = [ordered]@{
            skills = $skills
            money = if ($null -eq $faction.requirements.money) { 0 } else { $faction.requirements.money }
            installedAugmentations = if ($null -eq $faction.requirements.installedAugmentations) { 0 } else { $faction.requirements.installedAugmentations }
            backdooredServers = $backdoors
            companyReputation = $companyReputation
        }
        enemies = $enemies
        workKinds = @($faction.work)
    }
})
Write-JsonFile "factions.json" ([ordered]@{ factions = $factions })

# Augmentations.
$legacyAugmentations = Get-LegacyFile "augmentations.json" | ConvertFrom-Json
$augmentations = @($legacyAugmentations.augmentations | ForEach-Object {
    $augmentation = $_
    $sellers = @()
    if ($null -ne $augmentation.factions) { $sellers = @($augmentation.factions) }
    $prerequisites = @()
    if ($null -ne $augmentation.prerequisites) { $prerequisites = @($augmentation.prerequisites) }
    [ordered]@{
        id = $augmentation.name
        name = $augmentation.name.Replace('-', ' ')
        description = $augmentation.description
        sellerFactionIds = $sellers
        basePrice = $augmentation.basePrice
        baseReputation = $augmentation.baseReputation
        prerequisites = $prerequisites
        effects = $augmentation.effects
        repeatable = if ($null -eq $augmentation.repeatable) { $false } else { [bool]$augmentation.repeatable }
    }
})
Write-JsonFile "augmentations.json" ([ordered]@{ augmentations = $augmentations })

# Programs from legacy progression.
$legacyProgression = Get-LegacyFile "progression.json" | ConvertFrom-Json
$portByCapability = @{
    "port.ssh" = "ssh"
    "port.ftp" = "ftp"
    "port.smtp" = "smtp"
    "port.http" = "http"
    "port.sql" = "sql"
}
$programs = @($legacyProgression.programs | ForEach-Object {
    $program = $_
    $effects = @()
    foreach ($capability in $program.grantedCapabilityIds) {
        $effects += [ordered]@{ kind = "grantUnlock"; unlockId = $capability }
        if ($portByCapability.ContainsKey($capability)) {
            $effects += [ordered]@{ kind = "openPort"; port = $portByCapability[$capability] }
        }
    }
    [ordered]@{
        id = $program.id
        name = $program.name
        description = $program.description
        price = $program.price
        effects = $effects
    }
})
Write-JsonFile "programs.json" ([ordered]@{ programs = $programs })

# Network: old server stats/topology with stable hashed IDs, retained files and discovery bodies.
$legacyNetwork = Get-LegacyFile "network.json" | ConvertFrom-Json
$currentNetwork = Get-Content (Join-Path $OutputPath "network.json") -Raw | ConvertFrom-Json
$legacyDiscoveries = Get-LegacyFile "narrative/discoveries.json" | ConvertFrom-Json
$idsByHostname = @{}
foreach ($server in $legacyNetwork.servers) {
    $idsByHostname[$server.hostname] = Get-StableServerId $server.hostname
}
$servers = @($legacyNetwork.servers | ForEach-Object {
    $server = $_
    $ports = @()
    if ($null -ne $server.ports) { $ports = @($server.ports) }
    [ordered]@{
        id = $idsByHostname[$server.hostname]
        hostname = $server.hostname
        startingMoney = $server.startingMoney
        maximumMoney = $server.maximumMoney
        minimumSecurity = $server.minimumSecurity
        startingSecurity = $server.startingSecurity
        baseDifficulty = $server.baseDifficulty
        requiredHackingLevel = $server.requiredHackingLevel
        growthParameter = $server.growthParameter
        ramGb = $server.maximumRam
        ports = $ports
        requiredPorts = $server.requiredPorts
        startingRootAccess = [bool]$server.hasRootAccess
    }
})
$connections = @($legacyNetwork.connections | ForEach-Object {
    [ordered]@{
        from = $idsByHostname[$_.from]
        to = $idsByHostname[$_.to]
    }
})
$files = @()
$retainedPaths = @{
    "home|readme.txt" = $true
    "home|notes/boot.txt" = $true
    "home|scripts/hello.cs" = $true
    "n00dles|advert/new-cyberdeck.msg" = $true
}
foreach ($file in $currentNetwork.files) {
    $server = $currentNetwork.servers | Where-Object { $_.id -eq $file.serverId } | Select-Object -First 1
    if ($null -eq $server) { continue }
    $key = "$($server.hostname)|$($file.path)"
    if ($retainedPaths.ContainsKey($key)) {
        $files += [ordered]@{
            serverId = $idsByHostname[$server.hostname]
            path = $file.path
            content = $file.content
        }
    }
}
foreach ($discovery in $legacyDiscoveries.discoveries) {
    $files += [ordered]@{
        serverId = $idsByHostname[$discovery.hostname]
        path = $discovery.path
        content = $discovery.fileContent
    }
}
Write-JsonFile "network.json" ([ordered]@{
    homeServerId = $idsByHostname["home"]
    servers = $servers
    connections = $connections
    files = $files
})

# Stage 1 narrative: retain current starter narrative and add program-grant unlock metadata.
$currentNarrative = Get-Content (Join-Path $OutputPath "narrative.json") -Raw | ConvertFrom-Json
$existingUnlockIds = @{}
foreach ($unlock in $currentNarrative.unlocks) { $existingUnlockIds[$unlock.id] = $true }
$unlocks = @()
foreach ($unlock in $currentNarrative.unlocks) {
    $unlocks += [ordered]@{
        id = $unlock.id
        name = $unlock.name
        description = $unlock.description
    }
}
foreach ($capability in $legacyProgression.capabilities) {
    if ($capability.id -like "port.*" -or $capability.id -eq "action.nuke" -or $capability.id -eq "tool.network-map") {
        if (-not $existingUnlockIds.ContainsKey($capability.id)) {
            $unlocks += [ordered]@{
                id = $capability.id
                name = $capability.name
                description = $capability.description
            }
        }
    }
}
$entries = @($currentNarrative.entries | ForEach-Object {
    [ordered]@{ id = $_.id; textTemplate = $_.textTemplate }
})
$discoveries = @($currentNarrative.discoveries | ForEach-Object {
    [ordered]@{ id = $_.id; textTemplate = $_.textTemplate }
})
$dialogues = @($currentNarrative.dialogues | ForEach-Object {
    $entry = $_
    $nodes = @($entry.nodes | ForEach-Object {
        $node = $_
        $replies = @($node.replies | ForEach-Object {
            [ordered]@{ id = $_.id; text = $_.text; nextNodeId = $_.nextNodeId }
        })
        [ordered]@{ id = $node.id; text = $node.text; replies = $replies }
    })
    [ordered]@{ id = $entry.id; title = $entry.title; rootNodeId = $entry.rootNodeId; nodes = $nodes }
})
$guides = @($currentNarrative.journalGuideEntries | ForEach-Object {
    [ordered]@{
        id = $_.id
        title = $_.title
        content = $_.content
        requiredUnlockIds = @($_.requiredUnlockIds)
    }
})
Write-JsonFile "narrative.json" ([ordered]@{
    entries = $entries
    discoveries = $discoveries
    dialogues = $dialogues
    unlocks = $unlocks
    journalGuideEntries = $guides
})

Write-Host "Converted legacy content into $OutputPath"
