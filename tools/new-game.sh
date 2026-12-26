#!/bin/bash
# 照着样品搭一个新的小游戏：bash tools/new-game.sh Holdem
# 抄一份 Assets/Paws/Games/Sample，把名字全换掉。抄出来马上就能编译、能在大堂里玩，再把里面的规矩和画面一点点换成自己的。
# 怎么写见 文档/怎么加一个小游戏.md
N=$1; [[ "$N" =~ ^[A-Z][a-z0-9]{1,15}$ ]] || { echo "名字用一个英文词，首字母大写，后面是小写字母或数字，一共 2 到 16 个"; exit 1; }
id=${N,,}; case $id in sample|paws|blackjack) echo "这个名字已经有人用了"; exit 2;; esac
cd "$(dirname "$0")/../Assets/Paws/Games" || exit 9; [ -e "$N" ] && { echo "已经有 Games/$N 了"; exit 2; }
find Sample -type f ! -name '*.meta' | while read -r f; do
  t=${f//Sample/$N}; mkdir -p "$(dirname "$t")"
  sed -e '/override bool Sample => true/d' -e '/平时想看它/d' -e 's|/// 样品小游戏.*|/// 这个游戏的名字、介绍、三种语言的句子，和电脑补位怎么想。|' -e "s/Sample/$N/g" -e "s/\"sample\"/\"$id\"/g" "$f" > "$t"
done
echo "搭好了：Assets/Paws/Games/$N，编号 $id"; find "$N" -type f | sort
