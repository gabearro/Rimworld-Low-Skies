#!/bin/bash
# Render the Workshop clips from our own 1600 × 1100 RimWorld recordings.
# The scene uses 900 of the 1000 game rows. The master's footer is never included.
set -euo pipefail
export LC_ALL=C
here=$(cd "$(dirname "$0")" && pwd)
art="$here/../../Art/Print"
destination="${PRINT_TARGET:-$art/Video}"
mkdir -p "$destination"
command -v ffmpeg >/dev/null
test -n "$ORIGINALS"
node "$here/captions.cjs"
export MANIFEST="$here/../Gallery.json"

# Rotate the GIF's loop point so even a static Steam thumbnail is an action frame.
# Preserve chronological order in the continuous HD reel.
scene(){
 local y=$1 phase=$2 fps=$3
 local base="[0:v]crop=1600:900:0:$y"
 if [ "$phase" != 0 ];then
   base="$base,split[head][tail];[head]trim=end=$phase,setpts=PTS-STARTPTS[a];[tail]trim=start=$phase,setpts=PTS-STARTPTS[b];[b][a]concat=n=2:v=1:a=0"
 fi
 printf '%s' "$base,fps=$fps:round=up,format=rgb24[play];[1:v]format=rgba[label];[play][label]overlay=0:0:format=rgb:eof_action=repeat"
}
encode_clip(){
 local slug=$1 movie=$2 start=$3 span=$4 y=$5 phase=$6 width=$7 fps=$8 colors=$9 threshold=${10}
 test $((width%32)) -eq 0
 local h=$((width*9/16))
 local dst="$destination/$slug-$width-$fps-$colors-$threshold.gif"
 local cap="$art/Captions/$slug.png"
 ffmpeg -nostdin -y -v error -threads 3 -ss "$start" -t "$span" -i "$ORIGINALS/$movie" -framerate "$fps" -i "$cap" -filter_complex_threads 2 \
   -filter_complex "$(scene "$y" "$phase" "$fps"),scale=$width:$h:flags=lanczos,format=rgb24[v]" \
   -map '[v]' -an -fps_mode passthrough -pix_fmt rgb24 -c:v rawvideo -f rawvideo - \
  | "$destination/compress" "$width" "$h" "$threshold" \
  | ffmpeg -nostdin -y -v error -threads 2 -framerate "$fps" -video_size "$width"x"$h" -pixel_format rgb24 -f rawvideo -i - -filter_complex_threads 2 \
    -filter_complex "split[a][b];[a]palettegen=max_colors=$colors:stats_mode=full[p];[b][p]paletteuse=dither=none:diff_mode=rectangle" \
    -gifflags +offsetting+transdiff -loop 0 -map_metadata -1 "$dst"
 wc -c "$dst"
}
rows(){
 node -e 'for(const r of require(process.env.MANIFEST))if(r.source)console.log([r.file.slice(0,-4),r.source,r.start,r.length,r.cropY,r.phase,...r.encoding].join(" "))'
}
if [ "$#" -eq 5 ];then
 cc -O2 "$here/compress.c" -o "$destination/compress"
 read -r slug movie start span y phase _ < <(rows | grep "^$1-")
 encode_clip "$slug" "$movie" "$start" "$span" "$y" "$phase" "$2" "$3" "$4" "$5"
 exit 0
fi
if [ "$#" -eq 1 ] && [ "$1" = gif ];then
 cc -O2 "$here/compress.c" -o "$destination/compress"
 while read -r slug movie start span y phase width fps colors threshold;do
   encode_clip "$slug" "$movie" "$start" "$span" "$y" "$phase" "$width" "$fps" "$colors" "$threshold"
   candidate="$destination/$slug-$width-$fps-$colors-$threshold.gif"
   test "$(wc -c < "$candidate")" -lt 1000000
   cp "$candidate" "$destination/$slug.gif"
 done < <(rows)
 exit 0
fi
if [ "$#" -eq 1 ] && [ "$1" = hd ];then
 : > "$destination/edits.txt"
 while read -r slug movie start span y _;do
   ffmpeg -nostdin -y -loglevel error -threads 3 -ss "$start" -t "$span" -i "$ORIGINALS/$movie" -framerate 30 -i "$art/Captions/$slug.png" \
    -filter_complex_threads 2 -filter_complex "$(scene "$y" 0 30),format=yuv420p[v]" \
    -map '[v]' -an -fps_mode cfr -c:v libx264 -preset fast -crf 16 -threads 4 -movflags +faststart -map_metadata -1 -map_chapters -1 "$destination/$slug.mp4"
   echo "file '$slug.mp4'" >> "$destination/edits.txt"
 done < <(rows)
 ffmpeg -nostdin -y -v error -f concat -safe 1 -i "$destination/edits.txt" -c copy -movflags +faststart "$destination/Low-Skies-Gameplay.mp4"
 exit 0
fi
echo 'Choose gif or hd. For a single GIF, pass a two-digit clip number, width, frame rate, color count and threshold.'
exit 1
