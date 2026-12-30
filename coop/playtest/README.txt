QUIVER QUEST FOR TF.EX   /   0.1.0-beta.1   /   WINDOWS x64
BETA. UNTESTED WITH TWO PEOPLE OVER THE INTERNET.

Private two-player playtest for Sacred Ground, normal difficulty.
Both players need their own installed Windows Steam copy of TowerFall
Ascension, the Dark World DLC, Steam running, and the same preview ZIP.
Use the standard game files. Plan for around 1 GB of free space.

FIRST RUN
1. Extract the whole ZIP into a short, writable folder, such as
   Documents\QuiverQuest. Keep it outside the game's Steam directory.
2. Open "Play Quiver Quest.cmd". The first run downloads the official
   FortRise 5.5.2 and TF.EX 0.38.0 archives from GitHub and MessagePack
   and MessagePack.Annotations 2.5.303 from NuGet. Setup checks all four
   SHA-256 hashes. It updates those libraries only in the new game copy.
   No SDK or preinstalled mod loader is required. Select the Steam
   TowerFall.exe if asked. The supported Steam build is 27632138.
3. Allow startup to finish. The first load can take a minute. Stay on
   FortRise 5.5.2 and TF.EX 0.38.0 for this build. If online play requires
   a newer release, stop and record the version message.

START A GAME
- Select NETPLAY on both PCs. The ordinary CO-OP button is local play.
- Host chooses PRIVATE > CREATE, two players, one on each PC.
  Select QUEST PREVIEW as the game mode. Leave variants off, series
  disabled and spectators out. Choose Sacred Ground if asked for a map.
- Guest chooses PRIVATE > JOIN and enters the host's room code.
- Choose different archers and ready up. The preview loads Sacred Ground
  in Quest mode. It skips the local tutorial confirmation.
- Use the regular TF.EX leave option or Alt+F4. Restart both copies
  for another test if retry or the menu behaves unexpectedly.

LIMITS
This is an experimental playtest. GGRS transports inputs. Quest waits for
a real input from each seat. Campaign rollback, seamless reconnect, shared
progress, other towers, four players, Dark World mode, replay export and
other mods have not been validated. Do not rely on progress carrying over.
It uses a fresh local save, independent of standalone Quiver. Steam and
Steam achievements may still be active. Use a private room with a trusted
friend. The release includes detached Sigstore signatures for the ZIP
and mod DLL. Windows Authenticode signing is absent. There has been no
independent security audit. See the verification steps at
https://github.com/KaustubhLall/Quiver/blob/quest-v0.1.0-beta.1/VERIFY.md

If a problem occurs, save Playtest\FortRise\QuiverCoop.log from each PC
before launching again. Note who hosted, which wave, and what each player
saw. Remove personal details or room codes before sharing logs. Share only
the original ZIP. The generated Playtest folder contains your own game.

This preview is independent of the TowerFall, FortRise and TF.EX teams.
FortRise   https://github.com/FortRise/FortRise/releases/tag/5.5.2
TF.EX      https://github.com/Fcornaire/TF.EX/releases/tag/v0.38.0
GGRS FFI   https://github.com/Fcornaire/ggrs-ffi

If setup stops, read its error before retrying. A pre-existing Playtest
folder is deliberately left intact. Extract a fresh folder to retry.
Keep Windows security settings in place. If scripts are blocked, stop.
Do not drop the mod into a stock TF.EX 0.38.0 install. Its bundled
MessagePack 2.5.302 needs a security update. Use the isolated setup above.
Never copy an old Playtest or Downloads folder into this beta.
