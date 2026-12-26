from pathlib import Path
import datetime as dt,requests,sys,time,gzip
base=Path(__file__).parent
def get(day,lo=0,hi=24):
 name=base/('%02d-%02d-%02d.json.gz'%(day,lo,hi))
 if name.exists():return True
 ref=dt.datetime(2026,12,day)
 lo,hi=[(ref+dt.timedelta(hours=h)).isoformat(" ") for h in (lo,hi)]
 fields=['net_worth','player_damage','creep_kills','denies','kills','deaths','player_damage_taken','shots_hit','shots_missed']
 ext=','.join('coalesce("stats.'+s+'"[j],0)' for s in fields)
 sql=f"""SELECT match_id AS m,epoch(min(start_time))::BIGINT AS t,min(duration_s) AS d,
 string_agg(concat_ws(',',account_id,hero_id,if(team='Team0',0,1),assigned_lane,kills,deaths,if(won,1,0),{ext}), ';') AS p
 FROM (SELECT *,list_position("stats.time_stamp_s",360) AS j FROM match_player
 WHERE start_time>=TIMESTAMPTZ '{lo}+00' AND start_time<TIMESTAMPTZ '{hi}+00'
 AND game_mode='Normal' AND match_mode IN ('Unranked','Ranked') AND duration_s>=420)
 GROUP BY match_id HAVING count(*)=12"""
 t=time.monotonic()
 print('Query',lo,hi,flush=True)
 try:
  with requests.get('https://api.deadlock-api.com/v1/sql',params={'query':sql},headers={'User-Agent':'LaneScout/5 (historical lane validation)'},timeout=65,stream=True,allow_redirects=False) as r:
   if r.status_code!=200:print(r.status_code,flush=True);return False
   tmp=name.with_suffix('.tmp')
   with gzip.open(tmp,'wb',compresslevel=1) as f:
    for chunk in r.iter_content(1024*512):
     if f.tell()+len(chunk)>256*1024*1024:raise ValueError('Data window too large')
     f.write(chunk)
   tmp.replace(name)
   print(name.name,name.stat().st_size,round(time.monotonic()-t,1),'truncated',r.headers.get('x-truncated'),flush=True)
   return True
 except Exception as e: print(str(e)[:140],flush=True);return False
if __name__=='__main__':
 for arg in sys.argv[1:]:
  t=time.monotonic()
  if not get(*map(int,arg.split('-'))):raise SystemExit('Window failed. Check service limits before retrying.')
  if arg!=sys.argv[-1]:time.sleep(max(1,34-(time.monotonic()-t)))
