// QA only. Submit timestamp queries on Unity's D3D11 render thread. Read the ring without a flush.
#define COBJMACROS
#include <d3d11.h>
#include <stdint.h>
typedef struct {ID3D11Query *freq,*beg,*end;ID3D11Query *marks[12]; unsigned mask;int frame,live;} Pair;
static Pair p[32];
static ID3D11Device *dev;
static ID3D11DeviceContext *ctx;
static double result[4096];
static double at[4096][12];
__declspec(dllexport) double SectionTime(int f,int j){return f>0&&f<4096&&j>=0&&j<12?at[f][j]:0;}
#define API __declspec(dllexport)
API int AttachClock(ID3D11Texture2D *tex){
 if(!tex||dev)return 0;
 ID3D11Texture2D_GetDevice(tex,&dev);
 ID3D11Device_GetImmediateContext(dev,&ctx);
 for(int i=0;i<32;++i){
  D3D11_QUERY_DESC q={D3D11_QUERY_TIMESTAMP_DISJOINT,0};
  if(FAILED(ID3D11Device_CreateQuery(dev,&q,&p[i].freq)))return 0;
  q.Query=D3D11_QUERY_TIMESTAMP;
  for(int j=0;j<12;j++) if(FAILED(ID3D11Device_CreateQuery(dev,&q,&p[i].marks[j])))return 0;
  if(FAILED(ID3D11Device_CreateQuery(dev,&q,&p[i].beg))||FAILED(ID3D11Device_CreateQuery(dev,&q,&p[i].end)))return 0;
 }
 return 1;
}
static void __stdcall clockEvent(int event){
 if(event>=65536){
  int f=(event-65536)>>5,j=event&31;
  Pair *b=&p[f&31];
  if(ctx && f==b->frame && b->live==1 && j<12 && !(b->mask&(1u<<j))){
   ID3D11DeviceContext_End(ctx,(ID3D11Asynchronous*)b->marks[j]);
   b->mask|=1u<<j;
  }
  return;
 }
 int tick=event>>1;
 if(!ctx||tick<1||tick>=4096)return;
 Pair *a=&p[tick&31];
 if(!(event&1)){
   for(int k=0;k<32;k++){
    Pair *b=&p[k]; if(b->live!=2)continue;
    UINT64 x,y;
    D3D11_QUERY_DATA_TIMESTAMP_DISJOINT f;
    if(ID3D11DeviceContext_GetData(ctx,(ID3D11Asynchronous*)b->freq,&f,sizeof(f),1)==S_OK&&
       ID3D11DeviceContext_GetData(ctx,(ID3D11Asynchronous*)b->beg,&x,sizeof x,1)==S_OK&&
       ID3D11DeviceContext_GetData(ctx,(ID3D11Asynchronous*)b->end,&y,sizeof y,1)==S_OK){
     if(!f.Disjoint&&f.Frequency&&y>x)result[b->frame]=1000.*(double)(y-x)/f.Frequency;
     if(!f.Disjoint&&f.Frequency&&y>x){
      for(int m=0;m<12;m++)if(b->mask&(1u<<m)){
       UINT64 t=0;
       if(ID3D11DeviceContext_GetData(ctx,(ID3D11Asynchronous*)b->marks[m],&t,sizeof(t),1)==S_OK && t>=x && t<=y)
         at[b->frame][m]=1000.*(double)(t-x)/f.Frequency;
      }
     }
     b->live=0;
    }
   }
   if(a->live)return;
   a->frame=tick;a->live=1;a->mask=0;
   ID3D11DeviceContext_Begin(ctx,(ID3D11Asynchronous*)a->freq);
   ID3D11DeviceContext_End(ctx,(ID3D11Asynchronous*)a->beg);
 }else if(a->live==1&&a->frame==tick){
   ID3D11DeviceContext_End(ctx,(ID3D11Asynchronous*)a->end);
   ID3D11DeviceContext_End(ctx,(ID3D11Asynchronous*)a->freq);
   a->live=2;
 }
}
API void *ClockEvent(void){return clockEvent;}
API double ReadClock(int n){return n>0&&n<4096?result[n]:0;}
API void __stdcall closeClock(int unused){
 for(int i=0;i<32;i++){
  for(int j=0;j<12;j++)if(p[i].marks[j])ID3D11Query_Release(p[i].marks[j]);
  if(p[i].beg)ID3D11Query_Release(p[i].beg);
  if(p[i].end)ID3D11Query_Release(p[i].end);
  if(p[i].freq)ID3D11Query_Release(p[i].freq);
 }
 if(ctx)ID3D11DeviceContext_Release(ctx);
 if(dev)ID3D11Device_Release(dev);
 ctx=NULL;dev=NULL;
}
API void *CloseEvent(void){return closeClock;}
