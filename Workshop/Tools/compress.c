/* Temporal thresholding for low-bitrate GIF encoding of game screen recordings.
   Use the previous RGB triplet for sub-threshold compression noise. */
#include <stdio.h>
#include <stdlib.h>
#include <stdint.h>
int main(int argc,char **argv){
 if(argc!=4)return 2;
 int width=atoi(argv[1]),height=atoi(argv[2]),threshold=atoi(argv[3]);
 if(width<32 || height<32 || width>3000 || height>3000 || threshold<1 || threshold>32)return 3;
 size_t n=3UL*width*height;
 uint8_t *input=malloc(n),*hold=calloc(n,1);if(!hold||!input)return 4;
 for(int f=0;fread(input,1,n,stdin)==n;f++){
  for(size_t p=0;p<n;p+=3){
   int r=abs((int)input[p]-hold[p]),g=abs((int)input[p+1]-hold[p+1]),b=abs((int)input[p+2]-hold[p+2]);
   if(!f || (r+g*2+b)>4*threshold || r>threshold*2 || g>threshold*2 || b>threshold*2){
    hold[p]=input[p];hold[p+1]=input[p+1];hold[p+2]=input[p+2];
   }
  }
  if(fwrite(hold,1,n,stdout)!=n)return 5;
 }
 return 0;
}
