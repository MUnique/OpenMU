# Castle Siege mini-map and guild commands

During the battle (`Start` state), the guild master of each participating
alliance's master guild receives mini-map updates every three seconds while on
the Castle Siege map. Ordinary guild members and masters of allied member guilds
do not receive these tactical snapshots.

Updates show up to 1,000 players on the commander's own siege side, including
allied guilds, together with living castle gates and Guardian Statues. Players
on other maps and opposing sides are excluded. Updates stop when the battle
ends or the commander leaves the siege map.

The server pushes these updates automatically. The existing client protocol
has no mini-map subscription request or acknowledgment, so opening the UI does
not require a new request packet.

An alliance master can select one of seven command groups and place an attack,
defend, or wait order at a target coordinate. The server relays the selected
group and command to players on the same siege side and map, including the
commander. The group selects a numbered marker slot; it does not select a siege
side. Attempts are limited to one per second per player, including unauthorized
attempts, to keep repeated requests from flooding the siege's shared lock and
other players' connections.

The client must support the Castle Siege commander interface and the player
position (`B6`), NPC position (`BB`), and guild command (`B2:1D`) packets. Within
each update, the player packet replaces the position layer and the NPC packet
adds structures afterward. The commander position is already known locally;
the existing position packet has no separate commander-identity field.

## Player kills during the battle

During the battle, players of different siege sides may attack and kill each
other without becoming outlaws, and the attacks don't start the self-defense.
The attacking sides are enemies of each other as well as of the defenders.
This applies only on the Castle Siege map and only to players with a siege
side. Killing a player of the own side, or any player outside the battle, is
still a normal player kill.

## Gate and statue list

The list of castle gates and Guardian Statues, with their health, upgrade
levels and positions, is only answered while the Senior's window is open, and
only shows the structures to the guild master and assistant master of the
castle owner guild. Other players get an empty list.

## Friendly fire during the battle

During the battle, players of the same siege side can't damage each other,
including with area skills and pets. This applies only on the Castle Siege map
and only to players with a siege side.

## Castle Siege skills

Some skills can only be used on the Castle Siege map during the battle: Crescent
Moon Slash, Lance, Starfall, Spiral Slash, Mana Rays, Fire Blast, Charge, Stun,
Cancel Stun, Swell Mana, Invisibility, Cancel Invisibility and Abolish Magic.
Anywhere else, the server ignores them, and they cost no mana or ability. The
game client doesn't check that, so it may still show the animation to the player
who used the skill.

Some of them also need a position in a guild which takes part in the siege:

| Skill | Position |
|---|---|
| Stun, Cancel Stun, Swell Mana | Battle master |
| Invisibility, Cancel Invisibility | Guild master or assistant master |
| Abolish Magic | Guild master |

These rules are requirements in the
[skill configuration](../admin-panel/game-configuration.md#skills), which use
the following attributes. Remove a requirement from a skill to lift the
restriction, or add one to another skill to restrict it as well.

| Attribute | Value 1 for |
|---|---|
| *Is siege occupant* | all players on the Castle Siege map during the battle |
| *Is siege participant* | players of a siege side on the Castle Siege map |
| *Is guild master* | guild masters |
| *Is guild commander* | guild masters and assistant masters |
| *Is guild battle master* | battle masters |

![Requirements of the skill Stun](/img/server-features/castle-siege-skills.png)

## Restarting after a missed cycle end

When the server wasn't running at the end of a cycle (`EndCycle`), it notices
on the next start: if the selected guilds of a battle are still stored while
the schedule is already before the guild selection (`Notify`) of the next
cycle, the old registrations, marks and selected guilds are cleared, as the
cycle end would have done. A cycle which ended without selecting guilds leaves
no trace, so its registrations stay.

## Teleporting over gates

While a castle gate is closed, players can't use the Teleport or Teleport Ally
skill to cross it. The gate blocks a teleport when the straight line between
the start and the target passes through its area. An opened or destroyed gate
doesn't block teleports. The castle walls are ordinary terrain and are not
covered by this rule.

## Lord's Mix

The Senior offers the Lord's Mix to the guild master of the castle owner guild.
It needs 30 Jewels of Guardian, a Packed Jewel of Bless and a Packed Jewel of
Soul (30 jewels each) and 1,000,000,000 zen, and always succeeds. The result is
a random item of its list: in the Season 6 data, excellent weapons and armor
with two to four excellent options, and a few normal ones. Other players,
including the assistant master, get a message and nothing is taken.

The number of successful mixes is limited by *Lord's Mix Limit* of the castle
siege configuration (0 means no limit), per *Lord's Mix Limit Period*:

- **Day** (Season 6 data, one mix): the count starts again at midnight, server
  local time.
- **Siege Cycle:** the count is reset when a siege ends, also when the castle
  keeps its owner. A server start after the end of the siege keeps the count of
  the current cycle.

The count is kept in the database and read again for every mix, so the limit
also holds when the castle's map runs on several game servers.

The required items, the price and the possible results are those of crafting 18
of the Senior and can be changed like those of other craftings; each result item
can have its own excellent option chance. Existing Season 6 databases get the
Lord's Mix with the optional update "Lord's Mix".
