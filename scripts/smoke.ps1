# ChemVR runtime smoke test.
# Starts the packaged Spring Boot jar and checks the main HTTP endpoints.
param(
    # Keep the smoke server isolated from the normal local demo service.
    # Callers can still override this when a specific port is required.
    [int]$Port = 18080,
    # Offline QA can load the local model on first request. Keep the timeout
    # explicit and overridable so slow machines do not produce false failures.
    [int]$RequestTimeoutSec = 90
)
$ErrorActionPreference = 'Stop'
$reproCommand = ".\scripts\smoke.ps1 -Port $Port -RequestTimeoutSec $RequestTimeoutSec"
if ($RequestTimeoutSec -lt 1) {
    throw "RequestTimeoutSec must be at least 1 second. Reproduce: $reproCommand"
}
$root = Split-Path -Parent $PSScriptRoot
$backend = Join-Path $root 'chemvr-springboot'
$jar = Join-Path $backend 'target\chemvr-springboot-1.0.0-exec.jar'

if (-not (Test-Path -LiteralPath $jar -PathType Leaf)) {
    throw "Executable JAR not found: $jar"
}
$jarEntries = @(jar tf $jar 2>$null)
if ($LASTEXITCODE -ne 0 -or -not ($jarEntries -contains 'BOOT-INF/')) {
    throw "JAR is not a Spring Boot executable archive: $jar"
}

$outLog = Join-Path $env:TEMP 'chemvr-smoke-out.log'
$errLog = Join-Path $env:TEMP 'chemvr-smoke-err.log'

$existingListener = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue
if ($null -ne $existingListener) {
    throw "Smoke test port $Port is already in use. Stop the existing listener or pass -Port to an unused port."
}

$javaArgs = @(
    '-jar', ('"' + $jar + '"'),
    "--server.port=$Port",
    '--server.address=127.0.0.1',
    '--spring.datasource.url=jdbc:h2:mem:chemvr_smoke;DB_CLOSE_DELAY=-1;MODE=MySQL',
    '--spring.datasource.driverClassName=org.h2.Driver',
    '--spring.datasource.username=sa',
    '--spring.datasource.password=',
    '--spring.jpa.hibernate.ddl-auto=create-drop',
    '--spring.flyway.enabled=false'
)
$proc = Start-Process -FilePath 'java' -ArgumentList $javaArgs -WorkingDirectory $backend -WindowStyle Hidden -RedirectStandardOutput $outLog -RedirectStandardError $errLog -PassThru

function Get-Json($Uri) {
    $response = Invoke-RestMethod -Uri $Uri -TimeoutSec $RequestTimeoutSec
    if ($null -ne $response -and $response.PSObject.Properties.Name -contains 'code' -and
        $response.PSObject.Properties.Name -contains 'data') {
        return $response.data
    }
    return $response
}

function Post-Json($Uri, $Body) {
    $response = Invoke-RestMethod -Method Post -Uri $Uri -ContentType 'application/json; charset=utf-8' -Body $Body -TimeoutSec $RequestTimeoutSec
    if ($null -ne $response -and $response.PSObject.Properties.Name -contains 'code' -and
        $response.PSObject.Properties.Name -contains 'data') {
        return $response.data
    }
    return $response
}

function Post-AudioMultipart($Uri, [byte[]]$Audio, $FileName, $Fields) {
    Add-Type -AssemblyName System.Net.Http
    $client = [System.Net.Http.HttpClient]::new()
    $client.Timeout = [TimeSpan]::FromSeconds($RequestTimeoutSec)
    $form = [System.Net.Http.MultipartFormDataContent]::new()
    try {
        $content = [System.Net.Http.ByteArrayContent]::new($Audio)
        $content.Headers.ContentType = [System.Net.Http.Headers.MediaTypeHeaderValue]::Parse('audio/wav')
        $form.Add($content, 'audio', $FileName)
        foreach ($key in $Fields.Keys) {
            $form.Add([System.Net.Http.StringContent]::new([string]$Fields[$key]), [string]$key)
        }
        $response = $client.PostAsync($Uri, $form).GetAwaiter().GetResult()
        $null = $response.EnsureSuccessStatusCode()
        $payload = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
        if ($null -ne $payload -and $payload.PSObject.Properties.Name -contains 'code' -and
            $payload.PSObject.Properties.Name -contains 'data') {
            return $payload.data
        }
        return $payload
    }
    finally {
        $form.Dispose()
        $client.Dispose()
    }
}

function New-FixedMonoWav {
    $pcm = [byte[]](0, 0, 0, 0)
    $wav = New-Object byte[] (44 + $pcm.Length)
    [Text.Encoding]::ASCII.GetBytes('RIFF').CopyTo($wav, 0)
    [BitConverter]::GetBytes(36 + $pcm.Length).CopyTo($wav, 4)
    [Text.Encoding]::ASCII.GetBytes('WAVEfmt ').CopyTo($wav, 8)
    [BitConverter]::GetBytes(16).CopyTo($wav, 16)
    [BitConverter]::GetBytes([int16]1).CopyTo($wav, 20)
    [BitConverter]::GetBytes([int16]1).CopyTo($wav, 22)
    [BitConverter]::GetBytes(16000).CopyTo($wav, 24)
    [BitConverter]::GetBytes(32000).CopyTo($wav, 28)
    [BitConverter]::GetBytes([int16]2).CopyTo($wav, 32)
    [BitConverter]::GetBytes([int16]16).CopyTo($wav, 34)
    [Text.Encoding]::ASCII.GetBytes('data').CopyTo($wav, 36)
    [BitConverter]::GetBytes($pcm.Length).CopyTo($wav, 40)
    $pcm.CopyTo($wav, 44)
    return $wav
}

 $stage = 'startup'
try {
    $base = "http://localhost:$Port"
    $stage = 'readiness'
    $ready = $false
    for ($i = 0; $i -lt 90; $i++) {
        Start-Sleep -Seconds 1
        try {
            $status = Get-Json "$base/api/v1/vr/system/status"
            if ($null -ne $status) { $ready = $true; break }
        } catch {
        }
    }
    if (-not $ready) { throw 'Backend did not become ready' }

    $stage = 'system-status'
    $status = Get-Json "$base/api/v1/vr/system/status"
    Write-Output ('SYSTEM_STATUS=' + ($status | ConvertTo-Json -Compress -Depth 6))

    $stage = 'danger-flow'
    $dangerBody = @{ studentId='smoke'; experimentId='exp_acid_dilution'; operation='将水倒入浓硫酸' } | ConvertTo-Json
    $danger = Post-Json "$base/api/v1/vr/uploadOperation" $dangerBody
    Write-Output ('DANGER_STATUS=' + ($danger | ConvertTo-Json -Compress -Depth 6))

    $interceptBody = @{ studentId='smoke'; experimentId='exp_acid_dilution'; dangerLevel=3; dangerType='水倒入浓硫酸'; message='AI已拦截水入酸操作' } | ConvertTo-Json
    $intercept = Post-Json "$base/api/v1/vr/danger/intercept" $interceptBody
    Write-Output ('DANGER_INTERCEPT=' + ($intercept | ConvertTo-Json -Compress -Depth 6))

    $safeBody = @{ studentId='smoke'; experimentId='exp_acid_dilution'; operation='将浓硫酸倒入水'; operationType='pour' } | ConvertTo-Json
    $safe = Post-Json "$base/api/v1/vr/uploadOperation" $safeBody
    Write-Output ('SAFE_STATUS=' + ($safe | ConvertTo-Json -Compress -Depth 6))

    $stage = 'qa'
    $qaBody = @{ studentId='smoke'; experimentId='exp_acid_dilution'; question='浓硫酸应该怎么稀释'; source='text' } | ConvertTo-Json
    $qa = Post-Json "$base/api/v1/vr/qa" $qaBody
    Write-Output ('QA_ACCURATE=' + $qa.accurate)
    Write-Output ('QA_ANSWER_HEAD=' + $qa.answer.Substring(0, [Math]::Min(50, $qa.answer.Length)))

    $stage = 'speech-and-vision-status'
    $speechStatus = Get-Json "$base/api/v1/vr/speech/status"
    $visionStatus = Get-Json "$base/api/v1/vr/vision/status"
    Write-Output ('SPEECH_STATUS=' + ($speechStatus | ConvertTo-Json -Compress -Depth 6))
    Write-Output ('VISION_STATUS=' + ($visionStatus | ConvertTo-Json -Compress -Depth 6))

    $stage = 'speech-recognition'
    $voiceFixture = New-FixedMonoWav
    $speechFields = @{ sampleRate=16000; studentId='smoke'; experimentId='exp_acid_dilution'; runId='speech-run-001' }
    $speechRecognize = Post-AudioMultipart "$base/api/v1/vr/speech/recognize" $voiceFixture 'voice_fixture_16k_mono.wav' $speechFields
    Write-Output ('SPEECH_RECOGNIZE=' + ($speechRecognize | ConvertTo-Json -Compress -Depth 6))

    $streamStartBody = @{ sessionId='smoke-speech-session'; sampleRate=16000; studentId='smoke'; experimentId='exp_acid_dilution'; runId='speech-run-002' } | ConvertTo-Json
    $speechStreamStart = Post-Json "$base/api/v1/vr/speech/stream/start" $streamStartBody
    Write-Output ('SPEECH_STREAM_START=' + ($speechStreamStart | ConvertTo-Json -Compress -Depth 6))
    if ($speechStreamStart.status -eq 'STARTED') {
        $chunkFields = @{ sessionId='smoke-speech-session'; studentId='smoke'; experimentId='exp_acid_dilution'; runId='speech-run-002' }
        $speechStreamChunk = Post-AudioMultipart "$base/api/v1/vr/speech/stream/chunk" ([byte[]](0, 0, 0, 0)) 'voice_fixture_16k_mono.pcm' $chunkFields
        $speechStreamEnd = Post-Json "$base/api/v1/vr/speech/stream/end" $streamStartBody
        Write-Output ('SPEECH_STREAM_CHUNK=' + ($speechStreamChunk | ConvertTo-Json -Compress -Depth 6))
        Write-Output ('SPEECH_STREAM_END=' + ($speechStreamEnd | ConvertTo-Json -Compress -Depth 6))
    }

    $stage = 'teacher-dashboard'
    $dash = Get-Json "$base/api/v1/teacher/dashboard"
    Write-Output ('TEACHER_DASHBOARD=' + ($dash | ConvertTo-Json -Compress -Depth 6))
    if ($dash.totalLogs -ne 2 -or $dash.dangerLogs -ne 1) {
        throw "Danger candidate/interception was not coalesced (totalLogs=$($dash.totalLogs), dangerLogs=$($dash.dangerLogs))"
    }

    $stage = 'score-and-progress'
    $scoreBody = @{ studentId='smoke'; experimentId='exp_acid_dilution'; score=85; maxScore=100; completedSteps=6; totalSteps=6; dangerCount=2; durationSeconds=120; details='smoke' } | ConvertTo-Json
    $score = Post-Json "$base/api/v1/vr/submitScore" $scoreBody
    Write-Output ('SUBMIT_SCORE=' + ($score | ConvertTo-Json -Compress -Depth 6))

    $proceedBody = @{ studentId='smoke'; experimentId='exp_acid_dilution'; dangerLevel=3; dangerType='水倒入浓硫酸'; message='水倒入浓硫酸危险事件'; studentProceeded=$true } | ConvertTo-Json
    $proceed = Post-Json "$base/api/v1/vr/danger/report" $proceedBody
    Write-Output ('DANGER_PROCEED=' + ($proceed | ConvertTo-Json -Compress -Depth 6))

    $progressBody = @{ studentId='smoke'; experimentId='exp_acid_dilution'; experimentName='浓硫酸稀释安全实验'; currentStep=3; totalSteps=6; progress=50; score=68; status='IN_PROGRESS' } | ConvertTo-Json
    $progress = Post-Json "$base/api/v1/vr/progress" $progressBody
    Write-Output ('VR_PROGRESS=' + ($progress | ConvertTo-Json -Compress -Depth 6))

    $stage = 'integration-snapshot'
    $realtime = Get-Json "$base/api/v1/teacher/realtime"
    Write-Output ('INTEGRATION=' + ($realtime.integration | ConvertTo-Json -Compress -Depth 8))

    $stage = 'evidence-and-report'
    $cancelBody = @{ studentId='smoke'; experimentId='exp_acid_dilution'; dangerLevel=3; dangerType='水倒入浓硫酸'; message='水倒入浓硫酸危险事件'; studentProceeded=$false } | ConvertTo-Json
    $cancel = Post-Json "$base/api/v1/vr/danger/report" $cancelBody
    Write-Output ('DANGER_CANCEL=' + ($cancel | ConvertTo-Json -Compress -Depth 6))

    $dangerLogs = Get-Json "$base/api/v1/teacher/dangerLogs"
    Write-Output ('DANGER_LOG_COUNT=' + @($dangerLogs).Count)
    $proceedRecorded = @($dangerLogs) | Where-Object { $_.studentProceeded -eq $true }
    $cancelRecorded = @($dangerLogs) | Where-Object { $_.studentProceeded -eq $false }
    Write-Output ('PROCEED_RECORDED=' + @($proceedRecorded).Count)
    Write-Output ('CANCEL_RECORDED=' + @($cancelRecorded).Count)
    $interceptRecorded = @($dangerLogs) | Where-Object { $_.operationType -eq 'DANGER_INTERCEPT' }
    Write-Output ('INTERCEPT_RECORDED=' + @($interceptRecorded).Count)

    $offlineBody = @{ studentId='smoke'; question='中和反应是什么'; source='offline' } | ConvertTo-Json
    $offlineQa = Post-Json "$base/api/v1/vr/qa/offline" $offlineBody
    Write-Output ('OFFLINE_QA_ANSWER_HEAD=' + $offlineQa.answer.Substring(0, [Math]::Min(40, $offlineQa.answer.Length)))

    Add-Type -AssemblyName System.Drawing
    $bmp = New-Object System.Drawing.Bitmap 64,64
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.Clear([System.Drawing.Color]::Blue)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Jpeg)
    $bmp.Dispose()
    $jpegBytes = $ms.ToArray()
    $ms.Dispose()
    $frameData = [Convert]::ToBase64String($jpegBytes)
    $visionFrameBody = @{ frameData=$frameData; width=64; height=64; context=@{ studentId='smoke'; currentGesture='None'; detectedObjectCount=0; dangerEventCount=0 } } | ConvertTo-Json -Depth 6
    $visionFrame = Post-Json "$base/api/v1/vr/vision/frame" $visionFrameBody
    Write-Output ('VISION_FRAME_STATUS=' + $visionFrame.status)
    Write-Output ('VISION_FRAME_ENGINE=' + $visionFrame.engine)

    $report = Get-Json "$base/api/v1/teacher/student/smoke/report"
    Write-Output ('STUDENT_REPORT=' + ($report | ConvertTo-Json -Compress -Depth 6))

    if ($danger.status -ne 'DANGER') { throw 'Danger check did not return DANGER' }
    if ($intercept.status -ne 'INTERCEPTED') { throw 'AI danger interception was not recorded' }
    if ($safe.status -ne 'OK') { throw 'Safe acid-into-water check did not return OK' }
    if ($null -eq $qa.answer -or $qa.answer.Length -eq 0) { throw 'QA did not return an answer' }
    if ($speechStatus.status -ne 'READY') { throw "Speech engine is not ready (status=$($speechStatus.status))" }
    if ($speechRecognize.status -ne 'COMPLETED') { throw "Fixed mono WAV recognition failed (status=$($speechRecognize.status))" }
    if ($speechStreamStart.status -notin @('STARTED', 'UNAVAILABLE')) { throw "Unexpected speech stream start result: $($speechStreamStart.status)" }
    if ($speechStreamStart.status -eq 'STARTED' -and $speechStreamEnd.status -ne 'COMPLETED') { throw "Speech stream did not finish: $($speechStreamEnd.status)" }
    if ($visionFrame.status -ne 'OK') { throw 'Vision frame did not return OK' }
    if (@($proceedRecorded).Count -lt 1) { throw 'Proceed choice was not recorded in danger logs' }
    if (@($cancelRecorded).Count -lt 1) { throw 'Cancel choice was not recorded in danger logs' }
    if (@($interceptRecorded).Count -ne 1) { throw 'Danger upload and interception were not correlated to one AI event' }
    if (@($dangerLogs).Count -ne 3) { throw 'Unexpected duplicate danger log count' }
    if ($null -eq $report -or $null -eq $report.studentId) { throw 'Student report missing' }
    if ($realtime.integration.status -ne 'LIVE') { throw 'Integration snapshot is not LIVE' }
    if ($realtime.integration.vr.currentStep -ne 3) { throw 'VR progress was not propagated to integration snapshot' }
    if ($realtime.integration.ai.studentProceeded -ne $true) { throw 'AI danger decision was not propagated to integration snapshot' }
    if (@($realtime.integration.timeline).Count -lt 3) { throw 'Integration timeline is missing VR/AI events' }
    $interceptionEvents = @($realtime.integration.timeline | Where-Object { $_.operationType -eq 'DANGER_INTERCEPT' })
    if ($interceptionEvents.Count -ne 1) { throw "Integration timeline contains $($interceptionEvents.Count) AI interception events; expected exactly one" }
    Write-Output 'SMOKE_TEST_PASSED'
}
catch {
    $detail = $_.Exception.Message
    Write-Error ("SMOKE_TEST_FAILED stage={0}: {1}`nLogs: {2}; {3}`nReproduce: {4}" -f
        $stage, $detail, $outLog, $errLog, $reproCommand)
    throw
}
finally {
    if ($null -ne $proc -and -not $proc.HasExited) {
        Stop-Process -Id $proc.Id -Force
        $proc.WaitForExit(5000) | Out-Null
    }
    Write-Output 'SMOKE_PROCESS_STOPPED'
}
