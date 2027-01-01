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

# Event rules are authored content rather than legacy data: preserve an existing file and
# seed a new output directory from the checked-in authored rules.
$eventRulesPath = Join-Path $OutputPath "event-rules.json"
$authoredEventRulesPath = Join-Path $repoRoot "Content/event-rules.json"
if (-not (Test-Path $eventRulesPath)) {
    if (-not (Test-Path $authoredEventRulesPath)) {
        throw "Authored event rules file '$authoredEventRulesPath' was not found."
    }
    Copy-Item -Path $authoredEventRulesPath -Destination $eventRulesPath
}

# Balance: keep the legacy comments and verbatim values, plus analyzeDurationSeconds and startingMoney.
$legacyBalanceText = Get-LegacyFile "balance.json"
$currentBalance = ConvertFrom-JsonWithComments (Get-Content (Join-Path $OutputPath "balance.json") -Raw)
$lastBrace = $legacyBalanceText.LastIndexOf('}')
if ($lastBrace -lt 0) { throw "The legacy balance.json does not contain a JSON object." }
$balanceBody = $legacyBalanceText.Substring(0, $lastBrace).TrimEnd()
$analyzeDuration = ([double]$currentBalance.analyzeDurationSeconds).ToString(
    "0.0###########",
    [System.Globalization.CultureInfo]::InvariantCulture)
$balanceExtras = @(
    "",
    "  // Server analysis",
    "  // Duration of the server analysis operation in seconds.",
    "  `"analyzeDurationSeconds`": $analyzeDuration,",
    "",
    "  // Starting resources",
    "  // Money granted to a new game.",
    "  `"startingMoney`": 1000"
) -join "`n"
Set-Content -Path (Join-Path $OutputPath "balance.json") -Encoding UTF8 -Value ($balanceBody + "`n" + $balanceExtras + "`n}")
Write-JsonFile "manifest.json" ([ordered]@{
    formatVersion = 7
    narrative = [ordered]@{
        entries = "narrative-entries.json"
        discoveries = "narrative-discoveries.json"
        dialogues = "narrative-dialogues.json"
        unlocks = "narrative-unlocks.json"
        journalGuideEntries = "narrative-journal-guide-entries.json"
    }
    activities = [ordered]@{
        facilities = "facilities.json"
        courses = "courses.json"
        companies = "companies.json"
        crimes = "crimes.json"
    }
    factions = "factions.json"
    augmentations = "augmentations.json"
    hardware = "hardware.json"
    balance = "balance.json"
    network = [ordered]@{
        setup = "network.json"
        servers = "servers.json"
        connections = "network-connections.json"
        files = "network-files.json"
    }
    programs = "programs.json"
    eventRules = "event-rules.json"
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
Write-JsonFile "facilities.json" ([ordered]@{ facilities = $facilities })
Write-JsonFile "courses.json" ([ordered]@{ courses = $courses })
Write-JsonFile "companies.json" ([ordered]@{ companies = $companies })
Write-JsonFile "crimes.json" ([ordered]@{ crimes = $crimes })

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
$currentServers = Get-Content (Join-Path $OutputPath "servers.json") -Raw | ConvertFrom-Json
$currentFiles = Get-Content (Join-Path $OutputPath "network-files.json") -Raw | ConvertFrom-Json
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
foreach ($file in $currentFiles.files) {
    $server = $currentServers.servers | Where-Object { $_.id -eq $file.serverId } | Select-Object -First 1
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
})
Write-JsonFile "servers.json" ([ordered]@{ servers = $servers })
Write-JsonFile "network-connections.json" ([ordered]@{ connections = $connections })
Write-JsonFile "network-files.json" ([ordered]@{ files = $files })

# Stage 2 narrative: legacy events/discoveries/dialogues/unlocks, harvested prose and retained hardware bundle.
$legacyEvents = Get-LegacyFile "narrative/events.json" | ConvertFrom-Json
$legacyDialogue = Get-LegacyFile "narrative/dialogue.json" | ConvertFrom-Json

function Convert-Condition($condition) {
    if ($null -eq $condition) { return $null }
    $result = [ordered]@{ type = $condition.type }
    switch ($condition.type) {
        "allOf" {
            $result["conditions"] = @($condition.conditions | ForEach-Object { Convert-Condition $_ })
        }
        "anyOf" {
            $result["conditions"] = @($condition.conditions | ForEach-Object { Convert-Condition $_ })
        }
        "not" {
            $result["condition"] = Convert-Condition $condition.condition
        }
        "milestoneCompleted" {
            $result["milestoneId"] = $condition.milestoneId
        }
        "dialogueEntryCompleted" {
            $result["entryId"] = $condition.entryId
        }
        "dialogueChoiceRecorded" {
            $result["entryId"] = $condition.entryId
            $result["replyId"] = $condition.replyId
        }
        "discoveryRead" {
            $result["discoveryId"] = $condition.discoveryId
        }
        "capabilityAvailable" {
            $result["capabilityId"] = $condition.capabilityId
        }
        "programOwned" {
            $result["programId"] = $condition.programId
        }
        default { throw "Unknown legacy condition type '$($condition.type)'" }
    }
    return $result
}

$initializationText = @"
SYSTEM INITIALIZATION

Designation: NB-0001
Environment integrity: 98.7%
Local runtime: ACTIVE
External network access: RESTRICTED

Player capability profile: EMPTY

A minimal diagnostic interface is available.
Begin with: status
"@
$initializationText = ($initializationText -replace "`r`n", "`n").Trim("`r", "`n")

$entries = @(
    [ordered]@{ id = "system.initialization"; textTemplate = $initializationText }
)
foreach ($event in $legacyEvents.events) {
    $entries += [ordered]@{ id = $event.id; textTemplate = $event.message }
}
$entries += [ordered]@{
    id = "entries.hardware-advert"
    textTemplate = "The Kestrel-IX advert points you to a terminal hardware catalogue. You can now use <hardware>."
}
$entries += [ordered]@{
    id = "entries.hardware-purchased"
    textTemplate = "With the new hardware, you can now change the UI interface with <interface>."
}

$discoveries = @($legacyDiscoveries.discoveries | ForEach-Object {
    [ordered]@{
        id = $_.id
        textTemplate = $_.message
        hostname = $_.hostname
        path = $_.path
        classification = $_.requirement
    }
})

$dialogues = @($legacyDialogue.entries | ForEach-Object {
    $legacyEntry = $_
    $entry = [ordered]@{
        id = $legacyEntry.id
        kind = $legacyEntry.kind
        act = $legacyEntry.act
        category = $legacyEntry.category
        title = $legacyEntry.title
        rootNodeId = $legacyEntry.rootNodeId
    }
    if ($null -ne $legacyEntry.requirements) {
        $entry["requirements"] = Convert-Condition $legacyEntry.requirements
    }
    if ($null -ne $legacyEntry.pendingNotice) {
        $entry["pendingNotice"] = $legacyEntry.pendingNotice
    }
    $nodes = @($legacyEntry.nodes | ForEach-Object {
        $legacyNode = $_
        $replies = @($legacyNode.replies | ForEach-Object {
            $reply = [ordered]@{ id = $_.id; text = $_.text }
            if ($null -ne $_.nextNodeId) { $reply["nextNodeId"] = $_.nextNodeId }
            $reply
        })
        $additions = @($legacyNode.additions | ForEach-Object {
            [ordered]@{
                id = $_.id
                text = $_.text
                condition = Convert-Condition $_.condition
            }
        })
        [ordered]@{
            id = $legacyNode.id
            text = $legacyNode.text
            replies = $replies
            additions = $additions
        }
    })
    $entry["nodes"] = $nodes
    $entry
})

$unlocks = @($legacyProgression.capabilities | ForEach-Object {
    $unlock = [ordered]@{
        id = $_.id
        name = $_.name
        description = $_.description
    }
    if ($null -ne $_.initiallyAvailable -and [bool]$_.initiallyAvailable) {
        $unlock["initiallyAvailable"] = $true
    }
    $unlock
})
$unlocks += [ordered]@{
    id = "unlocks.hardware-command"
    name = "Hardware catalogue"
    description = "Browse and purchase hardware upgrades from the terminal."
}

$guides = @(
    [ordered]@{
        id = "journal.status"
        title = "STATUS"
        content = "Inspect the local runtime and player state with: status`nAvailable commands: status"
        requiredUnlockIds = @("player.inspect")
    },
    [ordered]@{
        id = "journal.host"
        title = "HOST CONTROLS"
        content = "Use help to see available commands. save and load manage your saves. exit leaves the game.`nAvailable commands: help, journal, save, load, reset, exit"
        requiredUnlockIds = @("host.controls")
    },
    [ordered]@{
        id = "journal.scan"
        title = "NETWORK DISCOVERY"
        content = "Use scan to discover hosts connected to your current server.`nAvailable command: scan"
        requiredUnlockIds = @("network.scan")
    },
    [ordered]@{
        id = "journal.analyze"
        title = "NETWORK ANALYSIS"
        content = "Use analyze <host> to inspect a discovered server before connecting.`nAvailable command: analyze <host>"
        requiredUnlockIds = @("network.analyze")
    },
    [ordered]@{
        id = "journal.connect"
        title = "NETWORK CONNECTION"
        content = "Use connect <host> to move between discovered hosts. Use home to return to your home server.`nAvailable commands: connect <host>, home"
        requiredUnlockIds = @("network.connect")
    },
    [ordered]@{
        id = "journal.root"
        title = "ACCESS"
        content = "Use nuke on the current server when your hacking level is sufficient to gain root access. Some hosts also need open ports: analyze shows them, and openport opens one once you own its program from the programs catalogue.`nAvailable commands: nuke, openport, programs"
        requiredUnlockIds = @("server.root-access")
    },
    [ordered]@{
        id = "journal.operations"
        title = "SERVER OPERATIONS"
        content = "On a rooted server, hack, grow and weaken change its resources and security.`nAvailable commands: hack, grow, weaken"
        requiredUnlockIds = @("server.operations")
    },
    [ordered]@{
        id = "journal.files"
        title = "FILES"
        content = "Use ls, cd and pwd to navigate. Use cat to read files. Use write to create or replace files.`nAvailable commands: ls, cd, pwd, cat, write, mkdir, rm"
        requiredUnlockIds = @("files.navigation")
    },
    [ordered]@{
        id = "journal.scripts"
        title = "AUTOMATION"
        content = "Create a script with write, then run <file> to start it.`nAvailable commands: run <file>, write"
        requiredUnlockIds = @("scripts.execute")
    },
    [ordered]@{
        id = "journal.expansion"
        title = "EXPANSION"
        content = "Your operational profile now includes distributed resources and optional human systems. Use help to explore the commands that are currently available.`nAvailable commands: botnet, botnet buy, botnet upgrade, cloud, cloud buy, cloud upgrade, cloud rename, study, train, company apply, company work, crime, stop, focus, activity"
        requiredUnlockIds = @("botnet.inspect")
    },
    [ordered]@{
        id = "journal.cloud"
        title = "CLOUD SERVERS"
        content = "Cloud servers are extra servers you own, with RAM for your scripts. Use cloud to list them.`nAvailable commands: cloud, cloud buy, cloud upgrade, cloud rename"
        requiredUnlockIds = @("cloud.inspect")
    },
    [ordered]@{
        id = "journal.factions"
        title = "FACTIONS"
        content = "Factions invite you once you meet their conditions. Use factions to see who has, join one, then work for it to earn reputation. Reputation buys augmentations; installing them starts a new run but keeps them.`nAvailable commands: factions, augmentations, install"
        requiredUnlockIds = @("factions.inspect")
    },
    [ordered]@{
        id = "journal.system"
        title = "SYSTEM CHANNEL"
        content = "Use system to open a channel to SYSTEM and put questions to it. Open an entry with system <entry>, choose a reply with system reply <reply>, and close the channel with system close.`nAvailable command: system"
        requiredUnlockIds = @("system.dialog")
    },
    [ordered]@{
        id = "journal.hardware"
        title = "HARDWARE"
        content = "Use hardware to inspect the catalogue and hardware buy <hardware> to purchase upgrades."
        requiredUnlockIds = @("unlocks.hardware-command")
    }
)
Write-JsonFile "narrative-entries.json" ([ordered]@{ entries = $entries })
Write-JsonFile "narrative-discoveries.json" ([ordered]@{ discoveries = $discoveries })
Write-JsonFile "narrative-dialogues.json" ([ordered]@{ dialogues = $dialogues })
Write-JsonFile "narrative-unlocks.json" ([ordered]@{ unlocks = $unlocks })
Write-JsonFile "narrative-journal-guide-entries.json" ([ordered]@{ journalGuideEntries = $guides })

Write-Host "Converted legacy content into $OutputPath"
