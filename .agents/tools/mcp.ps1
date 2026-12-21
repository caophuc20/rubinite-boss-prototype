# Minimal MCP-for-Unity HTTP client. Usage:
#   . e:/Demo/.agents/tools/mcp.ps1; McpCall 'read_console' @{ action='get'; types=@('error','warning') }
$script:McpUrl = 'http://127.0.0.1:8080/mcp'
$script:McpSessionFile = 'e:/Demo/Temp/mcp_session.txt'
$script:McpSession = $null
if (Test-Path $script:McpSessionFile) { $script:McpSession = (Get-Content $script:McpSessionFile -Raw).Trim() }
$script:McpId = [int](Get-Random -Maximum 100000)

function McpPost($obj) {
    $headers = @{ Accept = 'application/json, text/event-stream' }
    if ($script:McpSession) { $headers['mcp-session-id'] = $script:McpSession }
    $json = $obj | ConvertTo-Json -Depth 20 -Compress
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($json)
    $r = Invoke-WebRequest -Uri $script:McpUrl -Method Post -Body $bytes -ContentType 'application/json; charset=utf-8' -Headers $headers -UseBasicParsing -TimeoutSec 180
    if ($r.Headers['mcp-session-id']) { $script:McpSession = [string]$r.Headers['mcp-session-id'] }
    $content = [System.Text.Encoding]::UTF8.GetString($r.RawContentStream.ToArray())
    $lines = $content -split "`n" | Where-Object { $_ -like 'data:*' }
    if ($lines) { return ($lines | Select-Object -Last 1).Substring(5).Trim() }
    return $content
}

function McpInit {
    $script:McpSession = $null
    McpPost @{ jsonrpc = '2.0'; id = 0; method = 'initialize'; params = @{ protocolVersion = '2025-03-26'; capabilities = @{}; clientInfo = @{ name = 'kiro-sub'; version = '1' } } } | Out-Null
    $headers = @{ Accept = 'application/json, text/event-stream'; 'mcp-session-id' = $script:McpSession }
    Invoke-WebRequest -Uri $script:McpUrl -Method Post -Body '{"jsonrpc":"2.0","method":"notifications/initialized"}' -ContentType 'application/json' -Headers $headers -UseBasicParsing | Out-Null
    Set-Content -Path $script:McpSessionFile -Value $script:McpSession
}

# Runs C# through execute_code and appends the result to a log file (console output of some results gets swallowed).
function McpCode([string]$label, [string]$code, [string]$log = 'e:/Demo/Temp/mcp_log.txt') {
    try { $r = McpCall 'execute_code' @{ action = 'execute'; code = $code } } catch { $r = 'ERR: ' + $_.Exception.Message }
    Add-Content -Path $log -Value ("[" + (Get-Date -Format 'HH:mm:ss') + "] " + $label + ": " + $r)
}

function McpCall([string]$name, $arguments) {
    if (-not $script:McpSession) { McpInit }
    $script:McpId++
    try { $res = McpPost @{ jsonrpc = '2.0'; id = $script:McpId; method = 'tools/call'; params = @{ name = $name; arguments = $arguments } } }
    catch { McpInit; $script:McpId++; $res = McpPost @{ jsonrpc = '2.0'; id = $script:McpId; method = 'tools/call'; params = @{ name = $name; arguments = $arguments } } }
    try {
        $o = $res | ConvertFrom-Json
        if ($o.result.content) { return ($o.result.content | ForEach-Object { $_.text }) -join "`n" }
        return $res
    } catch { return $res }
}

function McpRead([string]$uri) {
    if (-not $script:McpSession) { McpInit }
    $script:McpId++
    $res = McpPost @{ jsonrpc = '2.0'; id = $script:McpId; method = 'resources/read'; params = @{ uri = $uri } }
    try { $o = $res | ConvertFrom-Json; return ($o.result.contents | ForEach-Object { $_.text }) -join "`n" } catch { return $res }
}

function McpTools {
    if (-not $script:McpSession) { McpInit }
    $script:McpId++
    McpPost @{ jsonrpc = '2.0'; id = $script:McpId; method = 'tools/list'; params = @{} }
}
