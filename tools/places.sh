#!/bin/bash
# places.sh：重拍“开一局”页上的四张场景小图，放进 Resources。改了场景的样子以后跑一次。
cd "$(dirname "$0")/.."; bash tools/unity.sh . shots thumb_ || exit 1
mkdir -p Assets/Paws/Shared/Resources/Paws/Places
for n in diner train terrace hotel; do python -c "from PIL import Image, ImageEnhance as E; E.Brightness(Image.open('Shots/thumb_$n.png').convert('RGB').resize((512,256), Image.LANCZOS)).enhance(1.0 if '$n'=='terrace' else 1.45).save('Assets/Paws/Shared/Resources/Paws/Places/$n.png')"; done
