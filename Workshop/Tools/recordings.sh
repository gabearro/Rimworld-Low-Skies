#!/bin/bash
# Render the Workshop clips from our original HD RimWorld recordings.
# Input for each recording is the 1600 x 1100 master with a 100 px footer.
# The scene uses the top 1600 x 1000, including the game's HUD on the raid.
set -euo pipefail
export LC_ALL=C
here=$(cd "$(dirname "$0")" && pwd)
art="$here/../../Art/Print"
destination="${PRINT_TARGET:-$art/Video}"
mkdir -p "$destination"
command -v ffmpeg >/dev/null
test -n "$ORIGINALS"
node "$here/captions.cjs"
cc -O2 "$here/compress.c" -o "$destination/compress"
encode_clip(){
 local slug=$1 movie=$2 start=$3 span=$4 width=$5 fps=$6 colors=$7 threshold=$8
 local h=$((width*72/100))
 h=$((2*((h+1)/2)))
 local dst="$destination/$slug-$width-$fps-$colors-$threshold.gif"
 local cap="$art/Captions/$slug.png"
  ffmpeg -nostdin -y -v error -threads 3 -ss "$start" -t "$span" -i "$ORIGINALS/$movie" -framerate "$fps" -i "$cap" -filter_complex_threads 2 \
   -filter_complex "[0:v]fps=$fps,crop=1600:1000:0:0,format=rgb24[play];[1:v]format=rgb24[label];[play][label]vstack=inputs=2:shortest=0,scale=$width:$h:flags=lanczos,format=rgb24[v]" \
   -map '[v]' -an -fps_mode passthrough -pix_fmt rgb24 -c:v rawvideo -f rawvideo - \
  | "$destination/compress" "$width" "$h" "$threshold" \
  | ffmpeg -nostdin -y -v error -threads 2 -framerate "$fps" -video_size "$width"x"$h" -pixel_format rgb24 -f rawvideo -i - -filter_complex_threads 2 \
    -filter_complex "split[a][b];[a]palettegen=max_colors=$colors:stats_mode=full[p];[b][p]paletteuse=dither=none:diff_mode=rectangle" \
    -gifflags +offsetting+transdiff -loop 0 -map_metadata -1 "$dst"
 wc -c "$dst"
}
export MANIFEST="$here/../Gallery.json"
if [ "$#" -eq 5 ];then
 args=$(node -e 'const r=require(process.env.MANIFEST).find(d=>d.file.startsWith(process.argv[1]+"-")); if(!r?.source)throw new Error("Missing clip");console.log([r.file.slice(0,-4),r.source,r.start,r.length].join(" "))' "$1")
 read -r slug movie start span <<< "$args"
 encode_clip "$slug" "$movie" "$start" "$span" "$2" "$3" "$4" "$5"
 exit 0
fi
if [ "$#" -eq 1 ] && [ "$1" = gif ];then
 while read -r slug movie start span width fps colors threshold;do
   encode_clip "$slug" "$movie" "$start" "$span" "$width" "$fps" "$colors" "$threshold"
   candidate="$destination/$slug-$width-$fps-$colors-$threshold.gif"
   test "$(wc -c < "$candidate")" -lt 1000000
   cp "$candidate" "$destination/$slug.gif"
 done < <(node -e 'for(const r of require(process.env.MANIFEST))if(r.source)console.log([r.file.slice(0,-4),r.source,r.start,r.length,...r.encoding].join(" "))')
 exit 0
fi
if [ "$#" -eq 1 ] && [ "$1" = hd ];then
 : > "$destination/edits.txt"
 while read -r slug movie start span;do
   ffmpeg -nostdin -y -loglevel error -threads 3 -ss "$start" -t "$span" -i "$ORIGINALS/$movie" -framerate 30 -i "$art/Captions/$slug.png" \
    -filter_complex_threads 2 -filter_complex "[0:v]fps=30,crop=1600:1000:0:0[play];[play][1:v]vstack=inputs=2:shortest=0,format=yuv420p[v]" \
    -map '[v]' -an -fps_mode cfr -c:v libx264 -preset fast -crf 16 -threads 4 -movflags +faststart -map_metadata -1 -map_chapters -1 "$destination/$slug.mp4"
   echo "file '$slug.mp4'" >> "$destination/edits.txt"
 done < <(node -e 'for(const r of require(process.env.MANIFEST))if(r.source)console.log([r.file.slice(0,-4),r.source,r.start,r.length].join(" "))')
 ffmpeg -nostdin -y -v error -f concat -safe 1 -i "$destination/edits.txt" -c copy -movflags +faststart "$destination/Low-Skies-Gameplay.mp4"
 exit 0
fi
echo 'Choose gif or hd. For a single GIF, pass a two-digit clip number, width, frame rate, color count and threshold.'
exit 1
