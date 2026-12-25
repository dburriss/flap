# A quick look at the flap command's prompts and a spinner: input, password, confirm, toggle,
# choose, choose --multi, then a spinner. Needs `flap` on the PATH (dotnet tool install -g flap-cli,
# or a binary from the releases). Run it from anywhere:
#   pwsh samples/flap-prompts.ps1
# Escape or Ctrl+C at any prompt stops the script. Prompts and the spinner draw on stderr, so the
# answers can be captured with $(...).
$ErrorActionPreference = 'Stop'

# The output of a command, or a stop when it exited non-zero (a cancelled prompt, or nobody to ask).
function Invoke-Flap {
    $out = & flap @args
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    $out
}

$name = Invoke-Flap input 'Name' --default world
$secret = Invoke-Flap password 'Token' --confirm

# confirm answers with its exit code: 0 for yes, 1 for no.
flap confirm 'Carry on?' --default yes
$carryOn = $LASTEXITCODE -eq 0

# toggle prints the chosen label.
$overwrite = Invoke-Flap toggle 'Overwrite it?' --default No
$delete = Invoke-Flap toggle 'Delete the account?' --affirmative Delete --negative Keep --default Keep

$region = Invoke-Flap choose --header 'Region' eu-west-1 us-east-1 ap-south-1

# --multi prints each chosen item on its own line.
$features = @(Invoke-Flap choose --multi --header 'Features' auth logs metrics) -join ', '

# A spinner at the end, while some "work" happens. The command's output and exit code are flap's.
flap spin --title "Setting up $name in $region" -- pwsh -NoProfile -Command 'Start-Sleep -Milliseconds 2500'

[Console]::Error.WriteLine("token: $($secret.Length) characters")
[Console]::Error.WriteLine("carry on: $carryOn, overwrite: $overwrite, delete: $delete, features: $features")
