#!/bin/bash
# 用法：tools/unity.sh <工程目录> <动作:setup,test,shots,build> [截图前缀，多个用 + 连]
# 平时只跑和改动有关的几项：ONLY=名字里的一段（正则） bash tools/unity.sh . test。发新版前，或者改动牵涉到各处时，再不带 ONLY 全跑一遍。
# 打包放到别处（制作人正开着游戏时用）：BUILD_TO=Builds/Check/ZhuaXiaLiuPai.exe bash tools/unity.sh . build
# 给别人玩的正式版：KIND=release；同样的设置、只多带自动检查：KIND=releaseCheck。不写就是开发版。
# 小游戏打自己的试玩包：METHOD=Paws.Games.某某.Editor.某某Build.Run bash tools/unity.sh . build。不写就跑 PawsCli.Run。
# 自动排队（全机最多 2 个）、检查内存和磁盘，最长 10 分钟。只打印错误和 PAWS 开头的结果行。
P=$(cd "$1" && pwd -W) || exit 9; WHAT=$2; FILTER=$3; PU=$(cygpath -u "$P")
LOCKS=${PAWS_LOCKS:-$(cygpath -u "${TEMP:-/tmp}")/paws-unity-locks}; mkdir -p "$LOCKS"   # 排队用的小文件夹
UNITY=${UNITY_EXE:-/d/Unity/6000.3.31f1/Editor/Unity.exe}; ME=""   # Unity 装在别处：UNITY_EXE=/c/…/Unity.exe
trap '[ -n "$ME" ] && rm -rf "$ME"' EXIT
free_gb(){ awk '/MemFree/{printf "%d",$2/1048576}' /proc/meminfo; }
disk_gb(){ df -BG "$1" | awk 'NR==2{gsub("G","",$4);print $4}'; }
W=0
while :; do
  for n in 1 2; do L="$LOCKS/u$n"
    [ -d "$L" ] && { o=$(cat "$L/pid" 2>/dev/null); [ -n "$o" ] && ! kill -0 "$o" 2>/dev/null && rm -rf "$L"; }
    if mkdir "$L" 2>/dev/null; then echo $$ > "$L/pid"; ME="$L"; break; fi
  done
  if [ -n "$ME" ]; then
    m=$(free_gb); if [ "$m" -ge 5 ] && [ "$(disk_gb /d)" -ge 6 ] && [ "$(disk_gb /c)" -ge 15 ]; then break; fi
    [ $((W%60)) -eq 0 ] && echo "资源不够，等一下：空闲内存 ${m}GB D $(disk_gb /d)GB C $(disk_gb /c)GB"; rm -rf "$ME"; ME=""
  fi
  sleep 3; W=$((W+3)); [ $W -gt 900 ] && { echo "等了 15 分钟还没轮到"; exit 8; }
done
[ -e "$PU/Temp/UnityLockfile" ] && tasklist //FI "IMAGENAME eq Unity.exe" //V 2>/dev/null | grep -q "$(basename "$PU")" && { echo "这个工程已被打开"; exit 7; }
S=$(date +%s); mkdir -p "$PU/Logs"; LOG="$PU/Logs/paws.log"; A=(-batchmode -projectPath "$P" -executeMethod "${METHOD:-Paws.App.Editor.PawsCli.Run}" -paws "$WHAT" -logFile "$P/Logs/paws.log"); [ -n "$FILTER" ] && A+=(-shotFilter "$FILTER"); [ -n "$ONLY" ] && A+=(-testFilter "$ONLY"); [ -n "$BUILD_TO" ] && A+=(-buildTo "$BUILD_TO"); [ -n "$KIND" ] && A+=("-$KIND")
timeout 600 "$UNITY" "${A[@]}"; R=$?
grep -E "^PAWS test" "$LOG" || { [[ "$WHAT" == *test* ]] && echo "!!! 没找到测试结果，不能算通过"; }   # 先单独打印，免得被下面截掉
grep -E "error CS[0-9]+|^PAWS|Scripts have compiler errors|No valid Unity Editor license|Crash!!!" "$LOG" | grep -vE "^PAWS (ik|tris|test|两臂|带牌) ?" | sort -u | head -60
echo "排队 ${W}s，运行 $(( $(date +%s)-S ))s，退出码 $R，完整日志 $LOG"; exit $R
