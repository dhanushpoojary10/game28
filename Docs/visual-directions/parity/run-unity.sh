#!/bin/bash
# Refreshes assets, plays the parity state in the editor, captures it and compares with the artifact capture.
# usage: run-unity.sh <name>      (writes Screenshots/<name>.png and parity/out/*)
cd "$(dirname "$0")/../../.."
NAME=${1:-p}
unity command editor.playmode stop >/dev/null 2>&1; sleep 3
unity command editor invoke_menu "Assets/Refresh" >/dev/null 2>&1; sleep 4
unity recompile 2>&1 | grep -v "^warning" | head -20
for i in $(seq 1 40); do s=$(unity status 2>&1 | tail -1); echo "$s" | grep -q ready && break; sleep 5; done
unity command editor invoke_menu "Game28/Game View Phone Size" >/dev/null 2>&1
unity command editor.playmode set_run_in_background >/dev/null 2>&1
unity command editor.playmode start >/dev/null 2>&1; sleep 10
unity command capture game_view --width 1080 --height 2340 --source camera --output-path Screenshots/$NAME.png >/dev/null 2>&1
python Docs/visual-directions/parity/compare.py Docs/visual-directions/parity/out/artifact_trick.png Screenshots/$NAME.png Docs/visual-directions/parity/out
