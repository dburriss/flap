#!/usr/bin/env bash
# End-to-end test of a published `flap` binary (Native AOT): every command at least once, with exit codes,
# and every prompt with nobody to ask (no stdin terminal, no controlling terminal, CI=1, --non-interactive).
#
#   e2e.sh [path/to/flap]
#
# Needs bash, git, seq and python3 (to drop the controlling terminal: macOS has no setsid command).
set -uo pipefail

FLAP="${1:-flap}"
FLAP="$(cd "$(dirname "$FLAP")" && pwd)/$(basename "$FLAP")"
[[ -x "$FLAP" ]] || { echo "no flap binary at $FLAP" >&2; exit 2; }
flap() { "$FLAP" "$@"; }

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
cd "$work"

pass=0; fail=0
ok()   { pass=$((pass + 1)); printf 'ok    %s\n' "$1"; }
bad()  { fail=$((fail + 1)); printf 'FAIL  %s\n' "$1"; [[ -n "${2:-}" ]] && printf '      %s\n' "$2"; }
# check NAME EXPECTED_CODE ACTUAL_CODE [OUTPUT GREP_PATTERN]
check() {
  local name="$1" want="$2" got="$3" out="${4:-}" pat="${5:-}"
  if [[ "$got" != "$want" ]]; then bad "$name" "exit $got, want $want; output: ${out:0:300}"; return; fi
  if [[ -n "$pat" ]] && ! LC_ALL=C grep -aqE -- "$pat" <<<"$out"; then bad "$name" "output lacks /$pat/: ${out:0:300}"; return; fi
  ok "$name"
}
noesc() { if grep -q $'\e' <<<"$2"; then bad "$1" "has escape codes: $(cat -v <<<"$2" | head -c 200)"; else ok "$1"; fi; }

# Run with no controlling terminal (new session), stdin from /dev/null unless piped.
notty() { python3 -I -c 'import os,sys; os.setsid(); os.execvp(sys.argv[1], sys.argv[1:])' "$@"; }

# ---------------------------------------------------------------- plan's verification list
git init -q -b main repo && git -C repo -c user.name=e2e -c user.email=e2e@example.invalid commit -q --allow-empty -m init && git -C repo branch feature
cur="$(git -C repo branch --show-current)"
branch=$(git -C repo branch --format='%(refname:short)' | notty "$FLAP" choose --default "$cur"); rc=$?
check "choose: branch from piped git branch, no tty -> default" 0 $rc "$branch" "^main$"

flap confirm "Deploy?" --default no </dev/null >/dev/null 2>&1; check "confirm --default no </dev/null -> 1" 1 $?

out=$(printf 'a.txt 12\nb.txt 345\n' | flap table --sep ' ' --no-header --theme cyberpunk); rc=$?
check "table --sep ' ' --no-header --theme cyberpunk" 0 $rc "$out" "b\.txt"
out=$(ls / | flap table --sep ' ' --theme winter 2>&1); check "ls | table --sep ' '" 0 $?

out=$(NO_COLOR=1 flap panel hi | cat -v); rc=$?
check "NO_COLOR=1 panel hi" 0 $rc "$out" "hi"; noesc "NO_COLOR=1 panel hi: no escapes" "$out"

start=$SECONDS; out=$(flap spin -- sleep 2 2>/dev/null); rc=$?
check "spin -- sleep 2" 0 $rc; (( SECONDS - start >= 2 )) || bad "spin waited for sleep"
out=$(flap spin -- sh -c 'echo out; exit 7' 2>/dev/null); check "spin passes stdout and exit code 7" 7 $? "$out" "^out$"
flap spin -- /no/such/program >/dev/null 2>&1; rc=$?; [[ $rc -ne 0 ]] && ok "spin missing program -> nonzero ($rc)" || bad "spin missing program -> nonzero"

out=$(seq 1 100 | flap track 2>/dev/null | tail -1); check "seq 1 100 | track | tail -1" 0 $? "$out" "^100$"
out=$(seq 1 100 | flap track --total 100 2>/dev/null | wc -l | tr -d ' '); check "track --total passes all lines" 0 $? "$out" "^100$"

# ---------------------------------------------------------------- prompts, non-interactive paths
out=$(echo hello | flap input "Name?" --answers-from-stdin); check "input --answers-from-stdin" 0 $? "$out" "^hello$"
out=$(flap input "Name?" --default bob </dev/null 2>/dev/null); check "input --default, no tty" 0 $? "$out" "^bob$"
out=$(echo s3cret | flap password --answers-from-stdin); check "password --answers-from-stdin" 0 $? "$out" "^s3cret$"
out=$(echo y | flap confirm --answers-from-stdin); check "confirm --answers-from-stdin y" 0 $?
out=$(echo n | flap confirm --answers-from-stdin); check "confirm --answers-from-stdin n" 1 $?
out=$(echo Off | flap toggle --affirmative On --negative Off --answers-from-stdin); check "toggle --answers-from-stdin" 0 $? "$out" "^Off$"
out=$(flap toggle --affirmative On --negative Off --default Off </dev/null 2>/dev/null); check "toggle --default, no tty" 0 $? "$out" "^Off$"
out=$(printf 'red\ngreen\n' | notty "$FLAP" filter --default green 2>/dev/null); check "filter --default, piped items" 0 $? "$out" "^green$"
out=$(notty "$FLAP" choose a b c --multi --default a --default c 2>/dev/null </dev/null); check "choose --multi defaults" 0 $? "$out" "^a$"
[[ "$(wc -l <<<"$out" | tr -d ' ')" == 2 ]] && ok "choose --multi prints two lines" || bad "choose --multi prints two lines" "$out"
out=$(printf 'line one\nline two\n' | flap write --answers-from-stdin); check "write --answers-from-stdin" 0 $? "$out" "line two"
out=$(flap write --default draft </dev/null 2>/dev/null); check "write --default, no tty" 0 $? "$out" "^draft$"

# ---------------------------------------------------------------- display commands
out=$(flap rule --title Hi --width 20); check "rule" 0 $? "$out" "Hi"
out=$(flap banner --font small Hi); check "banner" 0 $? "$out" "_"
out=$(flap style --fg red --bold hot --theme default); check "style" 0 $? "$out" "hot"
out=$(NO_COLOR=1 flap style --fg red --bold hot); noesc "style NO_COLOR" "$out"
out=$(flap format '[bold red]alert[/]'); check "format" 0 $? "$out" "alert"
out=$(flap list --style number one two); check "list --style number" 0 $? "$out" "1\..*one"
out=$(printf 'root\n  child\n    leaf\n' | flap tree); check "tree" 0 $? "$out" "leaf"
out=$(printf 'a 3\nb 5\n' | flap bar --title Bars); check "bar" 0 $? "$out" "Bars"
out=$(flap bar --vertical 'a 3' 'b 5'); check "bar --vertical" 0 $?
out=$(flap sparkline 1 5 2 8 3); check "sparkline" 0 $? "$out" "."
out=$(flap calendar --month 2026-12 --highlight 2026-12-25 --week-numbers); check "calendar" 0 $? "$out" "December"
out=$(echo '{"a":[1,2],"b":true}' | flap json --pretty); check "json --pretty" 0 $? "$out" '"a"'
out=$(echo '{"a":' | flap json); check "json invalid: shown as it is (no parse step)" 0 $? "$out" '^\{"a":$'
out=$(printf 'a: 1\nb: [x, y]\n' | flap yaml); check "yaml" 0 $? "$out" "a"
out=$(printf '# Title\n\n- item\n' | flap markdown); check "markdown" 0 $? "$out" "Title"
out=$(printf 'one\ttab\ntwo\n' | flap pager); check "pager piped: the text as it is" 0 $? "$out" "one	tab"
out=$(flap pager --line-numbers one two); check "pager arguments piped" 0 $? "$out" "^one$"
out=$(printf '1/4\n2/4\n4/4\n' | flap progress 2>&1 >/dev/null); check "progress N/TOTAL" 0 $?
out=$(printf '10%%\n50%%\n100%%\n' | flap progress --title Load 2>/dev/null); check "progress percent" 0 $?
out=$(flap theme list); check "theme list" 0 $? "$out" "cyberpunk"
out=$(flap theme preview cyberpunk); check "theme preview" 0 $?
out=$(flap completions bash); check "completions bash" 0 $? "$out" "complete"
out=$(flap docs); check "docs" 0 $? "$out" "flap"
out=$(flap docs --format json); check "docs --format json" 0 $? "$out" "\{"
out=$(flap docs --format man); check "docs --format man" 0 $? "$out" "\.TH"

# ---------------------------------------------------------------- usage errors
flap nope >/dev/null 2>&1; check "unknown command -> 2" 2 $?
flap table --border nope </dev/null >/dev/null 2>&1; check "bad option value -> 2" 2 $?

# ---------------------------------------------------------------- spin --tail, table --select, log, config, toggle --option
out=$(flap spin --tail 2 -- sh -c 'echo one; echo two' 2>&1 >/dev/null); check "spin --tail, success: nothing left" 0 $? "$out"
[[ "$out" != *one* ]] && ok "spin --tail, success: output dropped" || bad "spin --tail, success: output dropped" "$out"
out=$(flap spin --tail 1 -- sh -c 'echo one >&2; echo two >&2; exit 4' 2>&1 >/dev/null); check "spin --tail, failure: exit 4 and all output" 4 $? "$out" "one"

csv=$'name,cpu\nweb,40\n"db, primary",75'
out=$(printf '%s\n' "$csv" | notty "$FLAP" table --select --default 2 2>/dev/null); check "table --select --default 2, no tty" 0 $? "$out" '^"db, primary",75$'
printf '%s\n' "$csv" | notty "$FLAP" table --select >/dev/null 2>&1; check "table --select no default -> 3" 3 $?
out=$(printf '%s\n' "$csv" | notty "$FLAP" table --select --multi --default 1 --default 2 2>/dev/null | wc -l | tr -d ' '); check "table --select --multi defaults" 0 $? "$out" "^2$"
flap table --multi </dev/null >/dev/null 2>&1; check "table --multi without --select -> 2" 2 $?

out=$(flap log -l warn --prefix e2e -f k=v "hello world" 2>&1 >/dev/null); check "log text on stderr" 0 $? "$out" "^WARN  e2e: hello world k=v$"
noesc "log piped: no escapes" "$out"
out=$(flap log --format json --time "x" 2>&1); check "log --format json" 0 $? "$out" '^\{"time":"[0-9-]+T[0-9:]+","level":"info","msg":"x"\}$'
out=$(printf 'a\nb\n' | flap log -l debug 2>&1 | wc -l | tr -d ' '); check "log stdin lines" 0 $? "$out" "^2$"
out=$(FLAP_LOG_LEVEL=error flap log -l warn x 2>&1); check "FLAP_LOG_LEVEL drops lower levels" 0 $? "$out" "^$"
flap log -l fatal bye 2>/dev/null; check "log fatal -> 1" 1 $?

mkdir -p cfg && printf 'theme: winter\nwidth: 24\nlog:\n  warn: bold yellow\n' > cfg/.flap.yaml
out=$(cd cfg && flap config); check "config shows a project file's theme and where" 0 $? "$out" "theme +winter +\.flap\.yaml:1:8"
out=$(cd cfg && flap rule); check "config width applies" 0 $? "$out"
[[ ${#out} -eq 24 || $(printf '%s' "$out" | wc -m | tr -d ' ') -eq 24 ]] && ok "config width is 24 columns" || bad "config width is 24 columns" "$out"
out=$(cd cfg && FLAP_THEME=sand flap config); check "FLAP_THEME wins over the file" 0 $? "$out" "theme +sand +FLAP_THEME"
mkdir -p badcfg && printf 'width: [\n' > badcfg/.flap.yaml
out=$(cd badcfg && flap rule 2>&1); check "broken config file -> 2" 2 $? "$out" "\.flap\.yaml:1:8"
out=$(cd badcfg && flap --help 2>&1); check "help works with a broken config file" 0 $?
out=$(FLAP_CONFIG=/no/such.yaml flap rule 2>&1); check "missing FLAP_CONFIG -> 2" 2 $? "$out" "FLAP_CONFIG"

out=$(notty "$FLAP" toggle --option Retry --option Skip --option Abort --default Skip 2>/dev/null </dev/null); check "toggle --option --default, no tty" 0 $? "$out" "^Skip$"
notty "$FLAP" toggle --option a --option b </dev/null >/dev/null 2>&1; check "toggle --option no default -> 3" 3 $?
out=$(echo abort | flap toggle --option Retry --option Abort --answers-from-stdin 2>/dev/null); check "toggle --option from stdin" 0 $? "$out" "^Abort$"
out=$(notty "$FLAP" filter --fuzzy --default main main dev 2>/dev/null </dev/null); check "filter --fuzzy --default, no tty" 0 $? "$out" "^main$"

# ---------------------------------------------------------------- prompts with nobody to ask
# Each mode: stdin /dev/null; no controlling terminal; CI=1; --non-interactive. With a default: printed, exit 0
# (confirm: its answer's code). Without one: exit 3. --fail-if-no-tty: exit 3 even with a default.
run_mode() { # mode cmd...
  local mode="$1"; shift
  case "$mode" in
    devnull) "$FLAP" "$@" </dev/null ;;
    setsid)  notty "$FLAP" "$@" </dev/null ;;
    ci)      CI=1 "$FLAP" "$@" ;;
    nonint)  "$FLAP" --non-interactive "$@" ;;
  esac
}
for mode in devnull setsid ci nonint; do
  out=$(run_mode $mode input --default dflt 2>/dev/null </dev/null); check "[$mode] input --default" 0 $? "$out" "^dflt$"
  run_mode $mode input </dev/null >/dev/null 2>&1; check "[$mode] input no default -> 3" 3 $?
  run_mode $mode input --default d --fail-if-no-tty </dev/null >/dev/null 2>&1; check "[$mode] input --fail-if-no-tty -> 3" 3 $?
  run_mode $mode password </dev/null >/dev/null 2>&1; check "[$mode] password -> 3" 3 $?
  run_mode $mode confirm --default yes </dev/null >/dev/null 2>&1; check "[$mode] confirm --default yes -> 0" 0 $?
  run_mode $mode confirm --default no </dev/null >/dev/null 2>&1; check "[$mode] confirm --default no -> 1" 1 $?
  run_mode $mode confirm </dev/null >/dev/null 2>&1; check "[$mode] confirm no default -> 3" 3 $?
  out=$(run_mode $mode toggle --default No 2>/dev/null </dev/null); check "[$mode] toggle --default" 0 $? "$out" "^No$"
  run_mode $mode toggle </dev/null >/dev/null 2>&1; check "[$mode] toggle no default -> 3" 3 $?
  out=$(run_mode $mode choose a b --default b 2>/dev/null </dev/null); check "[$mode] choose --default" 0 $? "$out" "^b$"
  run_mode $mode choose a b </dev/null >/dev/null 2>&1; check "[$mode] choose no default -> 3" 3 $?
  out=$(run_mode $mode filter a b --default a 2>/dev/null </dev/null); check "[$mode] filter --default" 0 $? "$out" "^a$"
  run_mode $mode filter a b </dev/null >/dev/null 2>&1; check "[$mode] filter no default -> 3" 3 $?
  out=$(run_mode $mode write --default txt 2>/dev/null </dev/null); check "[$mode] write --default" 0 $? "$out" "^txt$"
  run_mode $mode write </dev/null >/dev/null 2>&1; check "[$mode] write no default -> 3" 3 $?
done

# ---------------------------------------------------------------- file
mkdir -p tree/sub && echo hi > tree/a.txt && ln -s sub tree/link
real="$(cd tree && pwd -P)"
out=$(cd tree && notty "$FLAP" file --default a.txt 2>/dev/null </dev/null); check "file prints an absolute path" 0 $? "$out" "^$real/a\.txt$"
out=$(cd tree && notty "$FLAP" file --relative --default ../tree/sub/../a.txt 2>/dev/null </dev/null); check "file --relative" 0 $? "$out" "^a\.txt$"
out=$(notty "$FLAP" file tree --directory --default tree/link 2>/dev/null </dev/null); check "file --directory takes a link to a directory" 0 $? "$out" "/tree/link$"
out=$(notty "$FLAP" file no/such 2>&1 </dev/null); check "file: missing PATH -> 2" 2 $? "$out" "does not exist"
notty "$FLAP" file --default tree/sub </dev/null >/dev/null 2>&1; check "file: a directory as --default without --directory -> 2" 2 $?
for mode in devnull setsid ci nonint; do
  out=$(run_mode $mode file --relative --default tree/a.txt 2>/dev/null </dev/null); check "[$mode] file --default" 0 $? "$out" "^tree/a\.txt$"
  run_mode $mode file tree </dev/null >/dev/null 2>&1; check "[$mode] file no default -> 3" 3 $?
  run_mode $mode file --default tree/a.txt --fail-if-no-tty </dev/null >/dev/null 2>&1; check "[$mode] file --fail-if-no-tty -> 3" 3 $?
done

# ---------------------------------------------------------------- image
python3 - <<'PY'
import struct, zlib
def chunk(t, d): return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d))
rows = b''.join(b'\0' + bytes([200, y * 8, 0]) * 32 for y in range(32))
open('pic.png', 'wb').write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', 32, 32, 8, 2, 0, 0, 0))
                            + chunk(b'IDAT', zlib.compress(rows)) + chunk(b'IEND', b''))
PY
out=$("$FLAP" image pic.png </dev/null); check "image into a pipe" 0 $? "$out" "^\[image: pic\.png 32x32\]$"
out=$("$FLAP" image <pic.png); check "image from stdin" 0 $? "$out" "^\[image: 32x32\]$"
out=$(FORCE_COLOR=3 "$FLAP" image pic.png --border rounded </dev/null); check "image in half-blocks" 0 $? "$out" "38;2;200;.*▀"
out=$("$FLAP" image pic.png --protocol kitty </dev/null); check "image --protocol kitty" 0 $? "$out" "_Ga=T,f=100,t=d,C=1,c=4,r=2,q=2,m=0;iVBOR"
out=$("$FLAP" image no.png 2>&1 </dev/null); check "image: missing file -> 1" 1 $? "$out" "^error: no\.png: not found$"
out=$(echo hello | "$FLAP" image 2>&1); check "image: not a PNG -> 1" 1 $? "$out" "not a PNG image"

echo
echo "passed $pass, failed $fail"
[[ $fail -eq 0 ]]
