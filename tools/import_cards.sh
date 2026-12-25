#!/bin/bash
# 把美术组导出的 53 张牌面拷进工程（50 幅牌面、牌背、警长、平民；只读美术文件夹），
# 再拷英语、德语的红标签（每种 52 小块，游戏里贴到原图上）。标签这样出：CARD_LANG=en python nosuit.py ../标签/en，de 也一样，只留“标签”文件夹里的图。
cd "$(dirname "$0")/.." || exit 9; ART="${CARD_ART:?先写明美术文件夹在哪：CARD_ART=文件夹 bash tools/import_cards.sh}"; DST=Assets/Paws/Shared/Resources/Paws/Cards; mkdir -p "$DST"
cp "$ART"/PNG/*.png "$DST"/ && ls "$DST"/*.png | wc -l
for l in en de; do mkdir -p "$DST/$l"; cp "$ART/红标签/$l"/*.png "$DST/$l"/ && ls "$DST/$l"/*.png | wc -l; done
