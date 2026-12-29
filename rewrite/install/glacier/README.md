# Glacier Mac removal commands

Glacier ships its own Mac launcher script. This source tree does not control the launcher UI or update an installed Glacier kit. Arctic Labs needs to package both generated files and connect the new command to an explicit removal choice.

From the repository root, pass the original Glacier script and a new staging directory to the packaging tool.

```sh
python3 -I rewrite/install/glacier/package.py "/path/to/Glacier/files/hsa-mac.sh" "/path/to/new-staging-directory"
python3 -I rewrite/install/glacier/test_package.py
```

Put the staged `hsa-mac.sh` and `uninstall.sh` together in Glacier’s next Mac kit alongside the existing patchers, helper and other resources. The packaging tool checks shell syntax and refuses to overwrite an existing folder. It leaves the original script untouched.

- Keep using `remove` for normal and unattended removal. This preserves settings.
- Offer `remove-complete` only after the player confirms deletion of saved Maccess settings, wording, logs and recovery copies. The script shows no dialogs. Never use this command for an update or repair.
- For a custom installation, append `--game-dir "/absolute/path/to/Hearthstone"` to either command. The folder must exist. Omitting the argument selects the standard installation.
- Keep using `install` and `status` as before. If removal fails, show the final `Not done` line and keep the kit available for a retry.

The shared uninstaller handles Maccess files. Glacier remains responsible for its library entry and downloaded kit.
