"""Publish a successful Unity WebGL build to Cloudflare Workers Static Assets.

Called automatically by CloudflareBuildHook. Authentication stays in Wrangler's
user profile, never in this repository or in the browser's game files.
"""
import argparse, datetime, hashlib, json, os, pathlib, re, shutil, subprocess, sys

PROJECT = pathlib.Path(__file__).resolve().parent.parent
VERSION = '4.168.0'

def pnpm():
    configured = os.environ.get('DIGDEEP_PNPM')
    choices = [configured, shutil.which('pnpm'), str(pathlib.Path.home()/'.cache/codex-runtimes/codex-primary-runtime/dependencies/bin/fallback/pnpm.cmd')]
    for p in choices:
        if p and pathlib.Path(p).is_file(): return p
    raise RuntimeError('Install Node.js and pnpm, or set DIGDEEP_PNPM. No deployment was performed.')

def wrangler(args, cwd):
    env = dict(os.environ, WRANGLER_SEND_METRICS='false', CI='true', NO_COLOR='1')
    # Reuse our installed official CLI when its version matches the pinned version.
    local = PROJECT/'Builds/CloudTools/node_modules/wrangler'
    node = shutil.which('node')
    package = local/'package.json'
    if node and package.is_file() and json.loads(package.read_text(encoding='utf-8')).get('version') == VERSION:
        command = [node, str(local/'bin/wrangler.js')]
    else:
        command = [pnpm(), 'dlx', 'wrangler@'+VERSION]
    result = subprocess.run([*command,*args],cwd=cwd,env=env,text=True,encoding='utf-8',errors='replace',stdout=subprocess.PIPE,stderr=subprocess.STDOUT,timeout=540)
    output = re.sub(r'\x1b\[[0-9;]*m','',result.stdout)
    if result.returncode: raise RuntimeError('Cloudflare deployment failed. Existing live version remains available.\n'+output[-6500:])
    return output

def deploy(build):
    build = build.resolve()
    if not (build/'index.html').is_file() or not (build/'Build').is_dir(): raise RuntimeError('Completed WebGL output is missing.')
    cache_version = datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%d%H%M%S%f')
    index = build/'index.html'
    html = index.read_text(encoding='utf-8')
    html = re.sub(r'(Build/[^\x27\x22?\s]+)(?:\?release=[0-9]+)?', lambda m: m.group(1)+'?release='+cache_version, html)
    index.write_text(html,encoding='utf-8')
    firebase_config = build/'firebase-config.json'
    configured = PROJECT/'Tools/Cloudflare/firebase-config.json'
    if configured.is_file(): shutil.copyfile(configured, firebase_config)
    if not firebase_config.is_file(): raise RuntimeError('Firebase public configuration is required for trial purchases. No deployment was performed.')
    firebase = json.loads(firebase_config.read_text(encoding='utf-8-sig'))
    if not firebase.get('apiKey') or not firebase.get('databaseURL'): raise RuntimeError('Firebase configuration is incomplete. No deployment was performed.')
    analytics = build/'analytics'
    analytics.mkdir(parents=True, exist_ok=True)
    for source, target in [('지표 보기.html','index.html'), ('metrics.js','metrics.js'), ('sample_digdeep.json','sample_digdeep.json')]:
        shutil.copyfile(PROJECT/'Tools/Analytics'/source, analytics/target)
    files = sorted(p for p in build.rglob('*') if p.is_file() and p.name not in {'release.json','_headers','wrangler.generated.json'})
    for p in files:
        if p.stat().st_size > 25*1024*1024: raise RuntimeError('Cloudflare asset exceeds 25 MiB. Build with Gzip + Decompression Fallback: '+p.name)
    release={'game':'DigDeep','built_at':datetime.datetime.now(datetime.timezone.utc).isoformat(),'repository':'https://github.com/sangbeen0912/DigDeep',
             'content':'digdeep-analytics-events-dashboard-2026-12-09','assets':[{'path':str(p.relative_to(build)).replace('\\','/'),'bytes':p.stat().st_size,'sha256':hashlib.sha256(p.read_bytes()).hexdigest()} for p in files]}
    (build/'release.json').write_text(json.dumps(release,ensure_ascii=False,indent=2),encoding='utf-8')
    (build/'_headers').write_text('/\n  Cache-Control: no-cache\n/index.html\n  Cache-Control: no-cache\n/release.json\n  Cache-Control: no-store\n/Build/*\n  Cache-Control: no-cache\n',encoding='utf-8')
    config={'name':'digdeep-game','account_id':'d1855e6cf036d2a12f1c4be8972b5e2f','compatibility_date':'2026-12-01','workers_dev':True,
            'assets':{'directory':str(build),'not_found_handling':'404-page','binding':'ASSETS','run_worker_first':True}}
    generated=PROJECT/'Builds/CloudflareDeployment';generated.mkdir(parents=True,exist_ok=True)
    worker=generated/'worker.generated.mjs'
    template=(PROJECT/'Tools/Cloudflare/worker-template.mjs').read_text(encoding='utf-8')
    worker.write_text(template.replace('__DIGDEEP_HTML__',json.dumps(html,ensure_ascii=False)).replace('__DIGDEEP_RELEASE__',json.dumps(release,ensure_ascii=False)),encoding='utf-8')
    config['main']=str(worker)
    config_path=generated/'wrangler.generated.json';config_path.write_text(json.dumps(config,indent=2),encoding='utf-8')
    output=wrangler(['deploy','--config',str(config_path)],PROJECT)
    urls=re.findall(r'https://[a-z0-9.-]+\.workers\.dev',output)
    if not urls: raise RuntimeError('Deployment returned no verified workers.dev URL.\n'+output[-3000:])
    report={'url':urls[-1],'worker':'digdeep-game','published_at':datetime.datetime.now(datetime.timezone.utc).isoformat(),'release':release,'automatic':True}
    (PROJECT/'Builds/CloudflareDeployment.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    (generated/'deploy.log').write_text(output,encoding='utf-8')
    print('DIGDEEP_CLOUDFLARE_DEPLOYED '+report['url'])

if __name__=='__main__':
    ap=argparse.ArgumentParser();ap.add_argument('--build',type=pathlib.Path,default=PROJECT/'Builds/CloudflareWeb');args=ap.parse_args()
    try: deploy(args.build)
    except Exception as error: print(str(error),file=sys.stderr);sys.exit(1)
