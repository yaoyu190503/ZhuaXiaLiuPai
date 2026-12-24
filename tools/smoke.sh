#!/bin/bash
# 打包后的自动试跑，约 45 秒。结果在 Shots/smoke/
cd "$(dirname "$0")/.." || exit 9; O="$(pwd -W)/Shots/smoke"; rm -rf Shots/smoke; mkdir -p Shots/smoke
timeout 120 "${EXE:-./Builds/ZhuaXiaLiuPai/ZhuaXiaLiuPai.exe}" -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile "$O/player.log" -pawsSmoke "$O"; echo "退出码 $?"
head -c 3000 Shots/smoke/smoke.txt; grep -iE "exception|shader.*(not found|unsupported)|missing" Shots/smoke/player.log | sort | uniq -c | head
