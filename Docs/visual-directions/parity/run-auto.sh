#!/bin/bash
# usage: run-auto.sh <menu name> <seconds>   Plays auto-played rounds under a theme and prints the errors the console collected.
cd "$(dirname "$0")/../../.."
unity command editor.playmode stop >/dev/null 2>&1; sleep 4
unity command editor invoke_menu "Game28/Parity Off" >/dev/null 2>&1; sleep 1.5
unity command editor invoke_menu "Game28/Theme/$1" >/dev/null 2>&1; sleep 1.5
unity command editor invoke_menu "Game28/Game View Phone Size" >/dev/null 2>&1; sleep 1.5
unity command editor invoke_menu "Game28/Toggle Auto Player" >/dev/null 2>&1; sleep 1.5
unity command editor.playmode start >/dev/null 2>&1; sleep 9; unity command editor.playmode stop >/dev/null 2>&1; sleep 5
unity command console clear >/dev/null 2>&1
unity command editor.playmode start >/dev/null 2>&1; sleep $2
unity command capture game_view --width 1080 --height 2340 --source camera --output-path Screenshots/auto_$1.png >/dev/null 2>&1
unity command console get > Screenshots/c.txt 2>&1
unity command editor.playmode stop >/dev/null 2>&1
unity command editor invoke_menu "Game28/Toggle Auto Player" >/dev/null 2>&1
python - <<'PY'
import re
t=open('Screenshots/c.txt',encoding='utf-8',errors='ignore').read()
errs=[m for m in re.finditer(r'"level":"(error)","logType":"(\w+)","message":"(.*?)","stackTrace":"(.*?)","seeded"',t)]
print("errors:",len(errs))
for m in errs[:4]: print(m.group(3)[:140],'||',m.group(4)[:200].replace('\n',' / '))
print("bids/trump logs:", len(re.findall(r'bid_place',t)), "sheet opens:", len(re.findall(r'ui_sheet_open',t)))
PY
