# Low Skies launch copies

**Steam and GitHub are private.** The current Workshop page and the in-game description are ready to use while the repository is private. They point players to the Workshop for feedback. The files here are optional drafts and have no effect on the installed mod.

## If Steam opens first

Keep [the active Steam text](../Description.bbcode) and the existing in-game description. Verify that the current item is **3867508148**, that the two required items are Harmony and Vehicle Framework, and that all seven clips play. Keep the existing package ID `gabriel.lowskies`. A separate decision is needed to change either service’s visibility.

## If the source opens later

1. After the repository has been made public with the owner’s approval, open [the source](https://github.com/gabearro/Rimworld-Low-Skies) and [the issue tracker](https://github.com/gabearro/Rimworld-Low-Skies/issues) signed out. Confirm that both load. Check the [release](https://github.com/gabearro/Rimworld-Low-Skies/releases/tag/v1.6.0) separately.
2. Use [the version with source links](Description-with-source.bbcode) for the existing Workshop page. [The in-game text](In-game-with-source.txt) belongs in the description field of About.xml. Store its line breaks as literal `\n` and XML-escape the content. Rebuild and verify the package before updating it.
3. Recheck both links from Steam and from RimWorld. Revisit the privacy labels in the repository and offline preview.

Run `python3 Workshop/Tools/launch.py` from the repository root to regenerate the two drafts after an edit. It writes local files only.

## Final private playtest

Keep a backup and use a copy of the colony. In a separate test profile enable only one copy of Low Skies, using the private subscription in place of the local copy. Keep the usual CE settings and the same vehicle extensions. Set different ammunition on the two Kestrel wings and save during a reload. Check the original weapons, remaining rounds and crew on return. Verify a raid with **Stay airborne**, door fire, squad insertion, extraction and a return flight. Check a colony gun beside an installed upgrade on a Kestrel. Save and reload during a rescue or pod transfer. Check the crew, patients, pod contents, fuel and ammunition after return. Compare the log and simulation speed against the same profile without the flight. Preserve the original save and the previous release for rollback.
