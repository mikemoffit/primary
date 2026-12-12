import pyarrow.dataset as ds, pyarrow.compute as pc, pyarrow.fs as fs, pyarrow.parquet as pq, sys, time, os
from urllib.parse import urlparse
R="2026-11-18.0"
W,S,E,N=-72.235,44.915,-72.180,44.960
p=urlparse(os.environ.get("HTTPS_PROXY") or os.environ.get("https_proxy"))
s3=fs.S3FileSystem(anonymous=True,region="us-west-2",proxy_options={"scheme":p.scheme,"host":p.hostname,"port":p.port,**({"username":p.username,"password":p.password} if p.username else {})})
def q(theme,typ):
    t=time.time()
    d=ds.dataset(f"overturemaps-us-west-2/release/{R}/theme={theme}/type={typ}/",filesystem=s3)
    f=(pc.field("bbox","xmin")<E)&(pc.field("bbox","xmax")>W)&(pc.field("bbox","ymin")<N)&(pc.field("bbox","ymax")>S)
    tb=d.to_table(filter=f)
    pq.write_table(tb,f"{typ}.parquet"); print(typ,tb.num_rows,round(time.time()-t),flush=True)
for a in sys.argv[1:]:
    q(*a.split("/"))
