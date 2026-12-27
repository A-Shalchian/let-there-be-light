#!/bin/bash
set -e
cd "$(dirname "$0")/.."
mkdir -p build/web
raw="-f rawvideo -pix_fmt bgra -s 1280x800 -r 30"
: > build/web/parts.txt
jobs=()
for i in 0 1 2 3; do
  echo "file part$i.mkv" >> build/web/parts.txt
  ./build/dev.exe demo $((i * 90)) 90 | ffmpeg -loglevel error -y $raw -i - -c:v libx264rgb -qp 0 -preset ultrafast build/web/part$i.mkv &
  jobs+=($!)
done
for j in "${jobs[@]}"; do wait "$j"; done
join="ffmpeg -loglevel error -y -f concat -i build/web/parts.txt -an -pix_fmt yuv420p"
$join -c:v libx264 -crf 21 -preset medium -movflags +faststart build/web/demo.mp4 &
a=$!
$join -c:v libvpx-vp9 -crf 34 -b:v 0 -deadline good -cpu-used 5 -row-mt 1 -threads 6 build/web/demo.webm &
b=$!
wait $a
wait $b
rm build/web/part?.mkv build/web/parts.txt
