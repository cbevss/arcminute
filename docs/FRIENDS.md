# Playing with friends

## Start a room

1. Open Friends, Play with Friends, and choose "Open a room".
2. Choose a mode and add drills.
3. Copy the invite code and send it to your friends.
4. They paste it under "Join a friend" and press Ready. Then you start.

A room holds eight players. Everybody needs the same version of Arcminute. Windows may ask once whether Arcminute may accept connections. Only the host has to allow it.

## Modes

| Mode | How it works |
|---|---|
| Race | Everybody plays the same layouts. The most points win |
| Last one standing | The lowest score of each round is out |
| Teams | Two teams. Each round adds the average of a team, so uneven teams are fair |
| Together | One goal for everybody's average |
| Walk a map | Explore a building together, see each other and point at places with V |

A match can mix aim drills, listening drills, Siege drills on a Siege map, [Sixth Sense](SIXTH_SENSE.md), exercises inside maps and questions, up to 12. You each play your own copy at the same time and see the others' scores live. There are no duels in which you shoot at each other.

Everybody has one attempt. Leaving a drill early costs the rounds you did not play. When the first player is done, the others get enough time to finish. After a round, click a score to watch it again.

## Friends in another home

The host has to be reachable from outside. There are three ways:

- **A private network** such as Tailscale or ZeroTier on both computers. This is the simplest, and nothing has to change in the router. The code includes that address.
- **Ask my router.** Arcminute asks the router to open a port while the room is open. Many routers have this switched off.
- **Open the port yourself.** Forward TCP port 47615 to your computer in the router and enter your public address before you open the room.

These ways have not been tried between two homes yet.

## Leaderboards

Every drill, quiz and level has its own leaderboard. Different guns, lengths, ways of answering, and mouse or controller have separate ones, because those scores cannot be compared. Questions answered with friends have their own leaderboard too: ten questions with a time limit. Repeating the same questions right after seeing the answers does not count, and neither does a listening run with another number of rounds. When you edit a drill of your own, it starts a new leaderboard.

You see your own best, people who played on your computer, and friends. Friends' scores arrive when you are in a room together, or with a file: "Save my score for a friend" on a leaderboard, and "Open a friend's scores" on the other side. "Checked" means that the score was worked out again from the recorded mouse movement. It cannot show who or what moved the mouse. "As sent" means that the player's own copy reported it.

There is no worldwide leaderboard. It would need a server and accounts.

## What is sent

Nothing leaves your computer until you open or join a room.

- The invite code contains the host's network addresses and a secret. Anybody who has it can join until the room closes.
- Players in the room get your name, a random number that tells players apart and that nobody else can use, your results, and the recorded mouse movement of each aim and listening round.
- They also get your best scores with dates, unless you switch that off under Leaderboards, Names and sharing.
- In a walk, the others see where you stand and look.

Messages go only between the players' computers and are encrypted with a key from the invite code. What friends sent stays in your data folder. You can remove a friend's scores under Names and sharing. The host keeps the results of the room, so only join people you trust to be fair.
