# Event metadata only. Never read prompts, transcripts, tool_input or file contents.
$ErrorActionPreference='Stop'
try {
    [Console]::InputEncoding=New-Object Text.UTF8Encoding($false)
    $bridge='__NOWCAST_BRIDGE__'
    $eventData=[Console]::In.ReadToEnd() | ConvertFrom-Json
    if(-not $eventData.hook_event_name){exit 0}
    $session=([string]$eventData.session_id -replace '[^A-Za-z0-9-]','')
    if($session.Length -gt 80){$session=$session.Substring(0,80)}
    if(-not $session){exit 0}
    $sessionFile=Join-Path $bridge ('claude-session-'+$session+'.json')
    $target=Join-Path $bridge 'claude-code.json'
    if($eventData.hook_event_name -eq 'SessionEnd') {
        Remove-Item -LiteralPath $sessionFile -ErrorAction SilentlyContinue
        $latest=Get-ChildItem -LiteralPath $bridge -Filter 'claude-session-*.json' | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
        if($latest){Copy-Item -LiteralPath $latest.FullName -Destination $target -Force}else{Remove-Item -LiteralPath $target -ErrorAction SilentlyContinue}
        exit 0
    }
    $state=switch([string]$eventData.hook_event_name){'UserPromptSubmit' {'Обрабатывает задачу'} 'PreToolUse' {'Инструмент: '+[string]$eventData.tool_name} 'PostToolUse' {'Работает над задачей'} 'Stop' {'Ожидает следующую задачу'} 'Notification' {'Ожидает ответа'} default {'Сессия открыта'}}
    $now=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds();$started=$now
    if(Test-Path -LiteralPath $sessionFile){try{$started=(Get-Content -LiteralPath $sessionFile -Raw | ConvertFrom-Json).Started}catch{}}
    $project=Split-Path -Leaf ([string]$eventData.cwd).TrimEnd('\','/')
    if(-not $project){$project='Claude Code'}
    [IO.Directory]::CreateDirectory($bridge) | Out-Null
    $json=@{Title=$project;State=$state;Updated=$now;Started=$started;Paused=$false} | ConvertTo-Json -Compress
    [IO.File]::WriteAllText($sessionFile,$json,(New-Object Text.UTF8Encoding($false)))
    $tmp=$target+'.'+$PID+'.tmp';[IO.File]::WriteAllText($tmp,$json,(New-Object Text.UTF8Encoding($false)))
    Move-Item -LiteralPath $tmp -Destination $target -Force
} catch { }
exit 0
