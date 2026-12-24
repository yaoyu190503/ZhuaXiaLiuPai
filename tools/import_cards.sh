#!/bin/bash
# 把美术组导出的 43 张牌面拷进工程（40 幅牌面、牌背、警长、平民；只读美术文件夹）
cd "$(dirname "$0")/.." || exit 9; SRC="/c/Users/yaoyu/Desktop/爪下留牌/美术组/牌面/灯下黑-去花色/PNG"; DST=Assets/Paws/Shared/Resources/Paws/Cards; mkdir -p "$DST"
cp "$SRC"/*.png "$DST"/ && ls "$DST"/*.png | wc -l
