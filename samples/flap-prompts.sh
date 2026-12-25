#!/usr/bin/env bash
# A quick look at the flap command's prompts and a spinner: input, password, confirm, toggle,
# choose, choose --multi, then a spinner. Needs `flap` on the PATH (dotnet tool install -g flap-cli,
# or a binary from the releases). Run it from anywhere:
#   bash samples/flap-prompts.sh
# Escape or Ctrl+C at any prompt stops the script. Prompts and the spinner draw on stderr, so the
# answers can be captured with $(...).
set -euo pipefail

# With `set -e`, a cancelled prompt (or nobody to ask) makes flap exit non-zero and the script stops.
name=$(flap input "Name" --default world)
secret=$(flap password "Token" --confirm)

# confirm answers with its exit code: 0 for yes, 1 for no.
if flap confirm "Carry on?" --default yes; then carry_on=true; else carry_on=false; fi

# toggle prints the chosen label.
overwrite=$(flap toggle "Overwrite it?" --default No)
delete=$(flap toggle "Delete the account?" --affirmative Delete --negative Keep --default Keep)

region=$(flap choose --header "Region" eu-west-1 us-east-1 ap-south-1)

# --multi prints each chosen item on its own line.
features=$(flap choose --multi --header "Features" auth logs metrics | paste -sd, -)

# A spinner at the end, while some "work" happens. The command's output and exit code are flap's.
flap spin --title "Setting up $name in $region" -- sleep 2.5

echo "token: ${#secret} characters" >&2
echo "carry on: $carry_on, overwrite: $overwrite, delete: $delete, features: $features" >&2
