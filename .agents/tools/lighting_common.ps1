# Shared helpers for the lighting checks. Log: e:/Demo/Temp/mcp_log_lighting.txt
$ProgressPreference = 'SilentlyContinue'
. e:/Demo/.agents/tools/mcp.ps1
$L = 'e:/Demo/Temp/mcp_log_lighting.txt'
function Code([string]$label, [string]$code) { McpCode $label $code $L; (Get-Content $L -Tail 1) }
function Log([string]$s) { Add-Content $L $s; $s }
function Console([string]$label) { $r = McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 50 }; Log ("console " + $label + ": " + $r) }
function WaitReady {
    for ($i = 0; $i -lt 180; $i++) {
        $r = McpCall 'execute_code' @{ action = 'execute'; code = 'return UnityEditor.EditorApplication.isCompiling + "|" + UnityEditor.EditorApplication.isUpdating;' }
        if ($r -match 'False\|False') { Log ("ready after " + $i + " polls") | Out-Null; return }
        Start-Sleep -Milliseconds 1000
    }
    Log 'WAIT TIMEOUT'
}
function Compile {
    McpCall 'read_console' @{ action = 'clear' } | Out-Null
    Log ('refresh: ' + (McpCall 'refresh_unity' @{ mode = 'if_dirty'; scope = 'all'; compile = 'request'; wait_for_ready = $true }))
    WaitReady
    Console 'after compile'
}
