from cut import av,wavfile,out,buffer,Path
folder=out/'Listening';folder.mkdir(exist_ok=True)
def mp3(idx,files):
 import numpy as np
 freq,pcm=wavfile.read('sound/'+files[0]+'.wav')
 tracks=[]
 for name in files:
  f,x=wavfile.read('sound/'+name+'.wav');assert f==freq
  if x.ndim==1:x=np.column_stack([x,x])
  if len(files)>1:x=np.vstack((x,np.zeros((int(f*.25),2),dtype='i2')))
  tracks.append(x)
 pcm=np.vstack(tracks)
 p=folder/f'{idx:02}.mp3'
 with av.open(str(p),'w') as mux:
  a=mux.add_stream('libmp3lame',rate=freq)
  a.cctx.layout='stereo';a.cctx.bit_rate=192000
  mux.metadata.update(dict(title=' / '.join(files),artist='VR Racing',album='NEW R09'))
  for j in range(0,len(pcm),1152):
   for packet in a.encode(buffer(pcm[j:j+1152],freq,j)):mux.mux(packet)
  for packet in a.encode():mux.mux(packet)
 with av.open(str(p)) as mux:
  seconds=sum(a.samples for a in mux.decode(audio=0))/freq
  assert abs(seconds-len(pcm)/freq)<.01
  print(idx,seconds)
for i,name in enumerate(['Boulevard','Canopy','Narrows','Suspension','Thermocline','Plateau','Concourse']):mp3(i,[name])
mp3(7,['Relay','Rift','CableWhip','Slab','Apex','Rival','Drop','Boost'])
mp3(8,['Velvet12','Hammer8','Sprint4','ArcMotor','Tour6'])
