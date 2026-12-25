// Compile the shared rules into offline data. Only the JSON goes into D3Watch.exe.
const fs = require('node:fs');
const vm = require('node:vm');
const source = ['catalog', 'model', 'themes', 'followers'].map(name =>
  fs.readFileSync('armory/' + name + '.js', 'utf8')).join('\n');
const data = vm.runInNewContext(source + '\n(' + compile.toString() + ')()');
fs.mkdirSync('obj', { recursive: true });
fs.writeFileSync('obj/Armory.json', JSON.stringify(data));

function compile() {
  const map = (obj, fn) => Object.fromEntries(Object.entries(obj).map(([k,v]) => [k,fn(v,k)]));
  const actors = {...heroes, ...followers};
  const sprite = { templarrelic:23, enchantressfocus:23, scoundreltoken:23, handcrossbow:11,
    quiver:12, shield:14, crusadershield:14, scythe:15, scythe2h:15, wand:16, staff:16,
    source:17, axe:18, axe2h:18, mightyweapon:18, mightyweapon2h:18, flail:19, flail2h:19,
    fistweapon:20, mojo:21, phylactery:21, bow:22, crossbow:22 };
  const presets = Object.keys(followers).flatMap(hero => Object.keys(followerModes).map(mode => makeFollower(hero, mode)));
  const variants = map(themes, (_,theme) => templates.map((t,i) => fromTemplate(i,{theme})));
  const examples = cn.filter(x => x.activity === '大秘境').map(fromProfile);
  for(const b of [...Object.values(variants).flat(), ...examples]) {
    if (!validate(b)) throw Error(b.name);
  }
  return { themes, variants, examples, presets, followerModes, slots:companionSlots, gems,
    primaryShards, weaponShards, shardPowers, streaks, priority:templates.map(t=>t.priority),
    portraits:{...portraitIndex,templar:1,enchantress:2,scoundrel:-1},
    names:map(actors,x=>x.name), followers,
    heroes: map(heroes,h=>({ passive:h.passive, powers:h.powers,
      skills:map(h.skills, ([name,runes])=>({ name, runes:runes || {} })) })),
    stats:map(stats,([name,secondary],k)=>({name,secondary:!!secondary, group:exclusive(k)})),
    items:map(items,(x,id)=>({name:x.name, effect:x.effect, type:x.type, slot:x.slot,
      icon:sprite[x.type] ?? (weapon(x)?13:slotIds.indexOf(x.slot)), eth:!!x.eth, set:!!x.set,
      power:!!x.power, category:cubeType(x), heroes:x.heroes,
      options:map(actors,(_,hero)=>choices({hero},id)),
      wearable:map(actors,(_,hero)=>companionSlots.flatMap((_,i)=>{
        const actor={hero,theme:'ether',gear:slots.map(()=>({id:''}))};
        return (followers[hero]?followerCanEquip(actor,i,id):i<13 && canEquip(actor,i,id)) ? [i] : [];
      })) })) };
}
