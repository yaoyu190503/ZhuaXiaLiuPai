#!/bin/bash
# 把美术组导出的 41 张牌面拷进工程（只读美术文件夹）
cd "$(dirname "$0")/.." || exit 9; SRC="/c/Users/yaoyu/Desktop/爪下留牌/美术组/牌面/灯下黑-全套/PNG"; DST=Assets/Paws/Shared/Resources/Paws/Cards; mkdir -p "$DST"
cp "$SRC"/*.png "$DST"/ && ls "$DST"/*.png | wc -l
