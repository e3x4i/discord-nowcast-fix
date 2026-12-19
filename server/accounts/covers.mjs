const time=()=>Math.floor(Date.now()/1000);
const reply=(error,status)=>new Response(error,{status});
async function digest(value){return Bufferless(await crypto.subtle.digest('SHA-256',new TextEncoder().encode(value)));}
async function allowance(env,key,limit){
 const row=await env.DB.prepare('INSERT INTO cover_upload_limits (bucket,count,expires_at) VALUES (?,1,?) ON CONFLICT(bucket) DO UPDATE SET count=count+1 RETURNING count')
  .bind(key,time()+120).first();
 return row.count<=limit;
}
export async function covers(request,env,url) {
 if(request.method==='POST'&&url.pathname==='/covers/upload') {
  const token=request.headers.get('Authorization')?.replace(/^Bearer /,'');
  let owner;
  if(token){
   if(!/^[A-Za-z0-9_-]{43}$/.test(token))return reply('Invalid session',401);
   owner=await env.DB.prepare('SELECT discord_id FROM sessions WHERE token_hash = ? AND expires_at > ?').bind(await digest(token),time()).first();
   if(!owner)return reply('Session expired; sign in again',401);
  }else{
   const installation=request.headers.get('X-Nowcast-Client')||request.headers.get('X-Nowcast-Installation');
   if(!/^[a-f0-9]{64}$/.test(installation||''))return reply('Valid installation identifier required',400);
   const ip=request.headers.get('CF-Connecting-IP');
   if(!ip)return reply('Upload connection unavailable',503);
   owner={discord_id:'guest:'+await digest(ip+':'+Math.floor(time()/86400))};
  }
  const minute=Math.floor(time()/60);
  if(!await allowance(env,'global:'+minute,120))return reply('Upload rate limit; try later',429);
  const connection=request.headers.get('CF-Connecting-IP')||owner.discord_id;
  if(!await allowance(env,'ip:'+minute+':'+await digest(connection),20))return reply('Upload rate limit; try later',429);
  const reader=request.body?.getReader();if(!reader)return reply('No image',400);
  let length=0;const parts=[];
  while(true){const {done,value}=await reader.read();if(done)break;length+=value.length;if(length>2097152){await reader.cancel();return reply('Image too large',413);}parts.push(value);}
  const bytes=new Uint8Array(length);let offset=0;for(const part of parts){bytes.set(part,offset);offset+=part.length;}
  let ext=null,mime=null;
  if(bytes.length>=8&&[137,80,78,71,13,10,26,10].every((b,i)=>bytes[i]===b)){ext='png';mime='image/png';}
  else if(bytes.length>=6&&['GIF87a','GIF89a'].includes(new TextDecoder().decode(bytes.slice(0,6)))){ext='gif';mime='image/gif';}
  else if(bytes.length>=3&&bytes[0]===255&&bytes[1]===216&&bytes[2]===255){ext='jpg';mime='image/jpeg';}
  if(!ext)return reply('PNG, JPEG or GIF required',415);
  const hash=[...new Uint8Array(await crypto.subtle.digest('SHA-256',bytes))].map(b=>b.toString(16).padStart(2,'0')).join('');
  const expiry=time()+(url.searchParams.get('kind')==='own'?21600:3600);
  const existing=await env.DB.prepare('SELECT id FROM cover_objects WHERE id = ?').bind(hash).first();
  if(existing){await env.DB.prepare('UPDATE cover_objects SET expires_at = MAX(expires_at, ?) WHERE id = ?').bind(expiry,hash).run();}
  else {
   const quota=await env.DB.prepare('SELECT COUNT(*) AS count, COALESCE(SUM(size),0) AS size FROM cover_objects WHERE owner = ? AND expires_at > ?').bind(owner.discord_id,time()).first();
   if(quota.count>=96||quota.size+length>25165824)return reply('Cover storage limit; try later',429);
   const storage=await env.DB.prepare('SELECT COALESCE(SUM(size),0) AS size FROM cover_objects').first();
   if(storage.size+length>134217728)return reply('Cover storage is full; try later',429);
   const statements=[env.DB.prepare('INSERT INTO cover_objects (id,owner,mime,ext,size,expires_at) VALUES (?,?,?,?,?,?)').bind(hash,owner.discord_id,mime,ext,length,expiry)];
   for(let p=0,index=0;p<bytes.length;p+=196608,index++) {
    let binary='';const chunk=bytes.subarray(p,p+196608);for(let q=0;q<chunk.length;q+=8192)binary+=String.fromCharCode(...chunk.subarray(q,q+8192));
    statements.push(env.DB.prepare('INSERT INTO cover_chunks (id,part,data) VALUES (?,?,?)').bind(hash,index,btoa(binary)));
   }
   await env.DB.batch(statements);
  }
  return new Response(env.PUBLIC_ORIGIN+'/covers/'+hash+'.'+ext,{headers:{'Content-Type':'text/plain','Cache-Control':'no-store'}});
 }
 const match=/^\/covers\/([a-f0-9]{64})\.(png|jpg|gif)$/.exec(url.pathname);
 if(match&&(request.method==='GET'||request.method==='HEAD')) {
  const image=await env.DB.prepare('SELECT mime,size FROM cover_objects WHERE id = ? AND ext = ? AND expires_at > ?').bind(match[1],match[2],time()).first();
  if(!image)return reply('Not found',404);
  const headers={'Content-Type':image.mime,'Content-Length':String(image.size),'Cache-Control':'public, max-age=3600','X-Content-Type-Options':'nosniff'};
  if(request.method==='HEAD')return new Response(null,{headers});
  const chunks=await env.DB.prepare('SELECT data FROM cover_chunks WHERE id = ? ORDER BY part').bind(match[1]).all();
  const bytes=new Uint8Array(image.size);let offset=0;for(const chunk of chunks.results){const part=atob(chunk.data);for(let i=0;i<part.length;i++)bytes[offset++]=part.charCodeAt(i);}
  return new Response(bytes,{headers});
 }
 return reply('Not found',404);
}
function Bufferless(buffer){let text='';for(const b of new Uint8Array(buffer))text+=String.fromCharCode(b);return btoa(text).replaceAll('+','-').replaceAll('/','_').replaceAll('=','');}
