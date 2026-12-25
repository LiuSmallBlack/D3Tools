"""Snapshot public solo results and independently sampled D3Speed GR equipment."""
from concurrent.futures import ThreadPoolExecutor
import json
import logging
import os
from pathlib import Path
from time import time
from urllib.parse import urlencode
from urllib.request import Request, urlopen

ROOT = Path(__file__).resolve().parent
KEYS = json.loads((ROOT / 'keys.json').read_text())
CACHE = ROOT / 'cache/players.json'
PUBLIC = ROOT.parent / 'site/live/cn.json'
SLOTS = [1, 8, 2, 5, 10, 6, 9, 7, 13, 11, 12, 4, 3]
THEMES = ['conflict', 'shard', 'free', 'ether', 'shadow', 'light']


def read(path):
    return json.loads(path.read_text()) if path.exists() else {}


def save(path, data):
    temp = path.with_suffix('.tmp')
    temp.write_text(json.dumps(data, ensure_ascii=False, separators=(',', ':')))
    os.replace(temp, path)


def get(endpoint, **params):
    url = 'https://wuwangcc.com/api/' + endpoint
    if params:
        url += '?' + urlencode(params)
    request = Request(url, headers={'User-Agent': 'D3Armory/1.3 (public leaderboard viewer)',
                                    'Accept': 'application/json'})
    with urlopen(request, timeout=25) as response:
        return json.load(response)


def load_board(meta):
    rows = get('game-ladder', id=meta['id'])['rows']
    results = [[rank, name.split('#')[0][:32], tier, ms, date]
               for rank, name, tier, ms, date, *_ in rows[:100]
               if 1 <= rank <= 100 and 1 <= tier <= 150 and 0 < ms <= 900000]
    if not results:
        raise ValueError('Empty results')
    return dict(id=meta['id'], season=meta['seasonNumber'], rows=results, fetched=int(time()))


def ladder(data, pool):
    index = get('game-ladder')['boards']
    jobs = {}
    for hero, mapping in KEYS['heroes'].items():
        matches = [item for item in index if item['mode'] == '赛季'
                   and item['group'] == mapping['name'] + '单人模式' and item['set'] == '全部']
        if not matches:
            continue
        latest = max(matches, key=lambda item: item['seasonNumber'])
        previous = data['boards'].get(hero, {})
        if latest['seasonNumber'] < data['season'] and latest['id'] == previous.get('id'):
            continue  # Completed archives only need one download.
        jobs[hero] = pool.submit(load_board, latest)
    for hero, job in jobs.items():
        try:
            data['boards'][hero] = job.result()
        except Exception as error:
            logging.warning('Solo board %s: %s', hero, type(error).__name__)
    data['checked'] = int(time())


def rolls(item):
    result = []
    for raw in item.get('stats', []):
        key = KEYS['attrs'].get(str(raw['k']))
        if item.get('gems') and ((item['slot'] == 1 and key == 'cdr') or
                                 (item['slot'] in (3, 4) and key == 'chd')):
            continue
        if key and key not in result:
            result.append(key)
    return result


def equipment(user, season):
    records = get('equipment', uid=user['uid'], season_id=season, hardcore=0)['snapshots']
    greater = [r for r in records if r['rift'] == 'gr' and r['hardcore'] is False]
    if not greater:
        return None
    source = max(greater, key=lambda r: r['captured_ms'])
    hero = source['hero_class'].lower()
    mapping = KEYS['heroes'][hero]
    gear = {x['slot']: x for x in source['items']}
    items = [KEYS['items'][str(gear[s]['sno'])] if s in gear else '' for s in SLOTS]
    if sum(bool(x) for x in items) < 12 or not items[11]:
        return None
    active = [['', ''] for _ in range(6)]
    for skill in source['skills']:
        key, runes = mapping['skills'][str(skill['power'])]
        active[skill['slot']] = [key, runes.get(str(skill['rune']), '')]
    passive = [mapping['passive'][str(k)] for k in source['passives'] if k]
    cube = [KEYS['items'][str(k)] if k else '' for k in source['cube']]
    gems = [next((x['name'] for x in gear.get(s, {}).get('gems', [])), '')
            for s in SLOTS[8:11]]
    return dict(hero=hero, player=user['nick'][:32], captured=source['captured_ms'],
                items=items, observed=[rolls(gear.get(s, {})) for s in SLOTS],
                cube=cube, gems=gems, active=active, passive=passive)


def refresh_players(data, players, pool):
    # Rotate through opt-in records per class, so a single class cannot fill the queue.
    now = int(time())
    cache = read(CACHE)
    if cache.get('season') != data['season']:
        cache = dict(season=data['season'], users={})
    users = cache['users']
    visible = {p['uid']: p for p in players if p.get('gear_available') == 1}
    for uid in list(users):
        if uid not in visible:
            del users[uid]
    queue = []
    for hero in KEYS['heroes']:
        eligible = [p for uid, p in visible.items() if p['class'].lower() == hero
                    and now - users.get(uid, {}).get('time', 0) >= 3600]
        eligible.sort(key=lambda p: p['updated_at'] or '', reverse=True)
        eligible.sort(key=lambda p: users.get(p['uid'], {}).get('time', 0))
        queue.extend(eligible[:4])
    jobs = {p['uid']: pool.submit(equipment, p, data['season']) for p in queue}
    successes = 0
    for uid, job in jobs.items():
        try:
            record = job.result()
            users[uid] = dict(time=now, record=record)
            successes += 1
        except (KeyError, TypeError, ValueError, IndexError):
            users[uid] = dict(time=now, record=None)
        except Exception as error:
            logging.warning('Equipment fetch: %s', type(error).__name__)
    if jobs and not successes:
        raise RuntimeError('No equipment responses')
    save(CACHE, cache)
    data['builds'] = sorted([u['record'] for u in users.values() if u['record']],
                            key=lambda r: r['captured'], reverse=True)
    data['synced'] = int(time())
    print('Equipment:', len(data['builds']), 'checked:', successes, flush=True)


def main():
    data = read(PUBLIC) or dict(boards={}, builds=[], season=0)
    with ThreadPoolExecutor(max_workers=3) as pool:
        board = get('leaderboard', season='true', view='cn')
        if board['is_archive'] or not board['list']:
            raise ValueError('Missing current players')
        season = int(board['season_id'])
        if season != data['season']:
            data.update(season=season, builds=[], synced=0)
        data['theme'] = THEMES[(season - 35) % len(THEMES)]
        try:
            ladder(data, pool)
        except Exception as error:
            logging.warning('Ladder index: %s', type(error).__name__)
        if data['boards']:
            save(PUBLIC, data)
        refresh_players(data, board['list'], pool)
        save(PUBLIC, data)


if __name__ == '__main__':
    main()
