"""一次性脚本：从 Radio Browser (radio-browser.info, 公有领域数据) 补充电台到内置清单。

来源：https://de1.api.radio-browser.info  —— topvote / topclick / bycountrycodeexact
策略：
- 只保留导航数据支持、且真实存在电台的国家代码；
- 过滤 lastcheckok、要求有效 http(s) 播放地址；
- 按 stationuuid 与规范化 URL 去重；
- 每个国家补足到 TARGET 个（已有则补齐，空白国家从热门/按国家榜取）；
- 输出字段与现有 stations.json 完全同构，解析器无需改动。
"""
import html
import json
import math
import re
import subprocess
from collections import Counter, defaultdict

MIRROR = 'https://de1.api.radio-browser.info'
UA = 'WinUi-NetRadio/1.0 (offline catalog build)'
TARGET = 6
MAX_ADD_PER_COUNTRY = 6

existing_path = 'Assets/Data/stations.json'
# 直接从导航数据源码提取受支持的 ISO2 代码，避免依赖临时文件。
nav_source = open('Data/CountryNavigationData.cs', encoding='utf-8').read()
nav = set(re.findall(r'\["([a-z]{2})"\]', nav_source))
data = json.load(open(existing_path, encoding='utf-8'))
rows = data['channels']


def clean_url(u):
    """反转义 HTML 实体（如 &amp;）， radio-browser 个别条目带此类转义。"""
    return html.unescape(str(u or '').strip())


def norm_url(u):
    return clean_url(u).rstrip('/').lower()


def country_of(r):
    return str(r.get('countrycode') or '').strip().lower()


def fetch(url):
    """用 curl 拉取 JSON，失败返回空列表。"""
    try:
        out = subprocess.run(
            ['curl', '-s', '-m', '30', '-A', UA, url],
            capture_output=True, text=True, encoding='utf-8', timeout=40,
        ).stdout
        parsed = json.loads(out)
        return parsed if isinstance(parsed, list) else []
    except Exception:
        return []


# ---- 现有条目索引 ----
seen_uuid, seen_url = set(), set()
for r in rows:
    u = str(r.get('stationuuid') or '').strip()
    if u:
        seen_uuid.add(u.lower())
    seen_url.add(norm_url(r.get('url_resolved') or r.get('url')))
    seen_url.add(norm_url(r.get('url')))
existing_by_country = Counter(country_of(r) for r in rows)

# ---- 候选池 1：热门榜（本地已缓存）----
candidates = []
for path in ('rb_topvote.tmp.json', 'rb_topclick.tmp.json'):
    try:
        candidates += json.load(open(path, encoding='utf-8'))
    except FileNotFoundError:
        pass

# ---- 候选池 2：国家覆盖不足的按国家直查（结果缓存，便于重复 dry-run）----
cache_path = 'rb_bycountry.cache.json'
try:
    by_country_cache = json.load(open(cache_path, encoding='utf-8'))
except FileNotFoundError:
    by_country_cache = {}
    targets = [code for code in sorted(nav) if existing_by_country.get(code, 0) < TARGET]
    print('按国家直查目标数:', len(targets))
    for code in targets:
        batch = fetch(f'{MIRROR}/json/stations/bycountrycodeexact/{code}'
                      f'?hidebroken=true&order=votes&reverse=true&limit=15')
        by_country_cache[code] = batch
    with open(cache_path, 'w', encoding='utf-8') as f:
        json.dump(by_country_cache, f, ensure_ascii=False)
else:
    print('使用按国家缓存:', len(by_country_cache), '个国家')

for batch in by_country_cache.values():
    candidates += batch

print('候选总数(含重复):', len(candidates))

# ---- 去重 + 过滤 ----
by_country = defaultdict(list)
for r in candidates:
    cc = country_of(r)
    if cc not in nav:
        continue
    if not r.get('lastcheckok', True):
        continue
    uuid = str(r.get('stationuuid') or '').strip().lower()
    url = norm_url(r.get('url_resolved') or r.get('url'))
    if not url.startswith(('http://', 'https://')):
        continue
    if uuid in seen_uuid or url in seen_url:
        continue
    seen_uuid.add(uuid)
    seen_url.add(url)
    by_country[cc].append(r)

# 同一国家内优先直连流（非 HLS、有明确 codec），HLS 排后面作为兜底。
for cc in by_country:
    by_country[cc].sort(key=lambda r: bool(r.get('hls')))

# ---- 每国补足到 TARGET ----
added = []
for cc, items in by_country.items():
    items.sort(key=lambda r: (
        str(r.get('url_resolved') or '').startswith('https'),
        int(r.get('votes') or 0) + int(r.get('clickcount') or 0),
    ), reverse=True)
    need = max(0, TARGET - existing_by_country[cc])
    take = min(need, MAX_ADD_PER_COUNTRY, len(items))
    for r in items[:take]:
        # Radio Browser 的 votes+clickcount 高达数十万，直接进入会盖过现有精选电台。
        # 用对数压缩映射到现有 popularity 量级（约 5~400），保持内部相对冷热顺序。
        raw = int(r.get('votes') or 0) + int(r.get('clickcount') or 0)
        popularity = min(400, max(5, round(5 + 42 * math.log10(1 + raw))))
        added.append({
            'id': str(r.get('name') or '').strip(),
            'title': str(r.get('name') or '').strip(),
            'description': str(r.get('tags') or '').strip(),
            'dj': '', 'djmail': '',
            'genre': str(r.get('tags') or '').replace('|', ',').strip(),
            'image': clean_url(r.get('favicon')),
            'largeimage': clean_url(r.get('favicon')),
            'xlimage': '',
            'listeners': str(r.get('clickcount') or 0),
            'lastPlaying': '',
            'updated': str(r.get('lastchangetime') or ''),
            'twitter': '', 'playlists': [],
            'stationuuid': str(r.get('stationuuid') or '').strip(),
            'name': str(r.get('name') or '').strip(),
            'country': str(r.get('country') or '').strip(),
            'countrycode': cc,
            'url_resolved': clean_url(r.get('url_resolved') or r.get('url')),
            'bitrate': str(r.get('bitrate') or 0),
            'codec': str(r.get('codec') or '').strip(),
            'hls': bool(r.get('hls')),
            'popularity': popularity,
        })

print('候选国家数:', len(by_country))
print('计划新增:', len(added))
print('新增国家数:', len(set(country_of(r) for r in added)))
print('新增后总数:', len(rows) + len(added))
print('新增后覆盖国家数:', len(set(existing_by_country) | set(country_of(r) for r in added)))

# ---- 写回（仅在 --apply 时）----
import sys
if '--apply' in sys.argv:
    data['channels'] = rows + added
    with open(existing_path, 'w', encoding='utf-8') as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
    print('已写回', existing_path)
