#!/bin/bash
# usage: run-sheet.sh <deco|heir|tour|obs> <menu|bid|trump> <a|b>
# Renders the design page's sheet and the Unity sheet in the same state and theme, and compares the panel area.
cd "$(dirname "$0")/../../.."
KEY=$1; SHEET=$2; VAR=$3
case $KEY in deco) TH="Velvet Room";; heir) TH="Heirloom";; tour) TH="Tournament";; obs) TH="Observatory";; esac
case $SHEET in menu) SM="Menu";; bid) SM="Bid";; trump) SM="Trump";; start) SM="Lobby Start";; host) SM="Lobby Host";; join) SM="Lobby Join";; wait) SM="Lobby Wait";; ready) SM="Lobby Ready";; closed) SM="Lobby Closed";; drop) SM="Lobby Drop";; esac
PAGE=sheets-redesign.html; case $SHEET in start|host|join|wait|ready|closed|drop) PAGE=lobby.html;; esac
SUF=""; [ "$VAR" = "b" ] && SUF="-b"
OUT=Docs/visual-directions/parity/out
node Docs/visual-directions/parity/cdp.mjs "file:///$(pwd -W)/Docs/visual-directions/$PAGE#parity=$SHEET-$KEY$SUF" $OUT/sh_${SHEET}_${KEY}${SUF//-/_}.png $OUT/m_${SHEET}_${KEY}${SUF//-/_}.txt
if [ -z "$NOUNITY" ]; then
unity command editor.playmode stop >/dev/null 2>&1; sleep 5
unity command editor invoke_menu "Game28/Theme/$TH" >/dev/null 2>&1; sleep 1.5
unity command editor invoke_menu "Game28/Parity On" >/dev/null 2>&1; sleep 1.5
unity command editor invoke_menu "Game28/Parity Sheet/$SM" >/dev/null 2>&1; sleep 1.5
if [ "$VAR" = "b" ]; then unity command editor invoke_menu "Game28/Parity Sheet/Variant B" >/dev/null 2>&1; else unity command editor invoke_menu "Game28/Parity Sheet/Variant A" >/dev/null 2>&1; fi
unity command editor invoke_menu "Game28/Game View Phone Size" >/dev/null 2>&1; sleep 1.5
unity command editor.playmode set_run_in_background >/dev/null 2>&1
unity command editor.playmode start >/dev/null 2>&1; sleep 9; unity command editor.playmode stop >/dev/null 2>&1; sleep 5
for try in 1 2 3; do
  unity command editor.playmode start >/dev/null 2>&1; sleep 13
  mkdir -p Screenshots
  unity command capture game_view --width 1080 --height 2340 --source camera --output-path Screenshots/sheet_${SHEET}_${KEY}${SUF//-/_}.png >/dev/null 2>&1
  sz=$(stat -c %s Screenshots/sheet_${SHEET}_${KEY}${SUF//-/_}.png 2>/dev/null || echo 0)
  [ "$sz" -gt 100000 ] && break
  unity command editor.playmode stop >/dev/null 2>&1; sleep 5
done
unity command editor.playmode stop >/dev/null 2>&1
fi
read X Y W H < <(python - <<PY
import re
for l in open("$OUT/m_${SHEET}_${KEY}${SUF//-/_}.txt", encoding="utf-8"):
    if l.startswith("section.panel") or l.startswith("div.toast"):
        f=l.split("|"); print(float(f[1])-6, float(f[2])-6, float(f[3])+12, float(f[4])+12); break
PY
)
python Docs/visual-directions/parity/compare_crop.py $OUT/sh_${SHEET}_${KEY}${SUF//-/_}.png Screenshots/sheet_${SHEET}_${KEY}${SUF//-/_}.png $OUT/cmp_${SHEET}_${KEY}${SUF//-/_} $X $Y $W $H
