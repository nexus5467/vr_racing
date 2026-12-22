from survey import *
def masks(i):
 e,r=load(i)
 key='Body' if i<=12 else 'PG86_Body' if i<=14 else 'G34_Body' if i<=16 else 'GMS_4x4_Body' if i==17 else 'Body_Front'
 x,t,*_=r[key];v=[]
 j=[0,0,1,2,0,0,1,1,0,2,0,1,0][i] if i<=12 else 1
 for c,s,f in chunks(x,t[j]):
  if i<=12:ok=(len(f) in [90,97] and s[0]>.32 and s[1]<.068 and c[2]>e[2,3]+.45)
  elif i<=17:ok=(len(f) in [12,20] and s[0]>.3 and abs(c[1]-e[1,3])<.19 and c[2]>e[2,3]+.48)
  else:ok=(abs(c[0])<.107 and s[1]>.21 and c[2]>1.87 and len(f) in (8,12) and s[2]<.10)
  if ok:v.extend(f.ravel())
  if i==4 and c[2]>.83 and abs(c[0])<.39 and c[1]>.739 and len(f) in range(35,120):
   print(i,'other',len(f),np.round(c,2),np.round(s,2))
 ids=np.unique(v)
 print(i,key,j,len(v)//3,len(ids))
 return struct.pack('<iii',len(x),j,len(ids))+ids.astype('<i4').tobytes()
with open('R13Park.bytes','wb') as w:
 for i in range(20):w.write(masks(i) if i not in (0,18) else bytes(12))
