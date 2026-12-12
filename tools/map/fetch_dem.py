import math, urllib.request, io, numpy as np, os
from PIL import Image
W,S,E,N=-72.240,44.910,-72.175,44.965
Z=14
def xy(lon,lat):
    n=2**Z; return (lon+180)/360*n, (1-math.asinh(math.tan(math.radians(lat)))/math.pi)/2*n
x0,y0=map(int,xy(W,N)); x1,y1=map(int,xy(E,S))
print(x0,x1,y0,y1)
mos=np.zeros(((y1-y0+1)*256,(x1-x0+1)*256),np.float32)
for x in range(x0,x1+1):
  for y in range(y0,y1+1):
    d=urllib.request.urlopen(f"https://elevation-tiles-prod.s3.amazonaws.com/terrarium/{Z}/{x}/{y}.png",timeout=30).read()
    a=np.asarray(Image.open(io.BytesIO(d)).convert("RGB")).astype(np.float32)
    mos[(y-y0)*256:(y-y0+1)*256,(x-x0)*256:(x-x0+1)*256]=a[...,0]*256+a[...,1]+a[...,2]/256-32768
np.savez("dem.npz",mos=mos,x0=x0,y0=y0,z=Z)
print(mos.shape,mos.min(),mos.max(),np.median(mos))
