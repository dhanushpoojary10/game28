#!/bin/bash
# usage: run-theme.sh <key: deco|heir|tour|obs> <menu name: "Velvet Room"|Heirloom|Tournament|Observatory>
# Renders the artifact phone for that theme, plays the same moment in Unity under that theme, captures it and compares.
cd "$(dirname "$0")/../../.."
KEY=$1; MENU=$2
EDGE="/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"
"$EDGE" --headless=new --disable-gpu --hide-scrollbars --force-device-scale-factor=1 --virtual-time-budget=15000 --window-size=1080,2340 --screenshot="$(pwd -W)/Docs/visual-directions/parity/out/artifact_$KEY.png" "file:///$(pwd -W)/Docs/visual-directions/index.html#parity=$KEY" >/dev/null 2>&1
unity command editor.playmode stop >/dev/null 2>&1; sleep 3
unity command editor invoke_menu "Assets/Refresh" >/dev/null 2>&1; sleep 8
unity command editor invoke_menu "Game28/Theme/$MENU" >/dev/null 2>&1
unity command editor invoke_menu "Game28/Game View Phone Size" >/dev/null 2>&1
unity command editor.playmode set_run_in_background >/dev/null 2>&1
unity command editor.playmode start >/dev/null 2>&1; sleep 9
mkdir -p Screenshots
unity command capture game_view --width 1080 --height 2340 --source camera --output-path Screenshots/theme_$KEY.png >/dev/null 2>&1
unity command editor.playmode stop >/dev/null 2>&1
python Docs/visual-directions/parity/compare.py Docs/visual-directions/parity/out/artifact_$KEY.png Screenshots/theme_$KEY.png Docs/visual-directions/parity/out/$KEY
