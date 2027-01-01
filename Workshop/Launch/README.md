# Steam and GitHub

[Subscribe on Steam](https://steamcommunity.com/sharedfiles/filedetails/?id=3867508148) · [Download the mod](https://github.com/gabearro/Rimworld-Low-Skies/releases/latest/download/Low-Skies.zip) · [Report a bug](https://github.com/gabearro/Rimworld-Low-Skies/issues)

[Description-with-source.bbcode](Description-with-source.bbcode) is the text for the [Workshop page](../Description.bbcode). [In-game-with-source.txt](In-game-with-source.txt) is the description from the mod’s About.xml with the line breaks restored.

## Checking a release

1. Run `python3 Workshop/Tools/launch.py` from the repository root to regenerate both text files. Then run `python3 Workshop/Tools/check.py --vectors`. The [Workshop guide](../README.md) includes the artwork and preview commands.
2. Keep the existing item ID `3867508148` and package ID `gabriel.lowskies`. Harmony and Vehicle Framework are required. Combat Extended is optional.
3. Check that the Workshop page, GitHub repository, issue tracker and latest download open in a signed-out browser. Compare the manual ZIP against the game files in the release. Steam alone includes About/PublishedFileId.txt.
4. Test with one copy of the mod and a disposable colony. Check loading and saving during a flight, a hoist and a cargo transfer. Check the original crew, ammunition, pod contents and fuel on return.
