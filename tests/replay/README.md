# Replaying the lane study

The application uses the embedded `model.tsv` for population effects and the previous basic scorer. It uses `form.tsv` for the v5 player model and map-side effects. The study tools are optional. The app never downloads a training set.

## Data

Run these commands from this directory on Windows x64 with Python 3.12 and the .NET Framework compiler. The original analysis used NumPy 2.3.5, pandas 3.1.2, requests 2.34.2 and LightGBM 4.7.0. Only training requires LightGBM. Install the study dependencies in an isolated Python environment.

```powershell
python -m pip install numpy pandas requests lightgbm
```

The original queries used [Deadlock API's public data lake](https://deadlock-api.com/data-dumps). Check [current availability and limits](https://api.deadlock-api.com/docs) before using the legacy SQL endpoint. The fetch script spaces calls and stops on an error. Each argument specifies a December 2026 day, start hour and exclusive end hour, in UTC. The following windows correspond to successful downloads only.

```powershell
python fetch.py 15-0-12 17-12-24 18-0-12 19-0-12 20-0-12 20-12-24 21-0-12 21-12-24 22-0-12 22-12-20
python prepare.py
```

Keep extracts private. They include public player and match IDs so that the replay can assemble histories. The original data is excluded. Unordered capped queries, late matches and corrections can change the sample. A new download cannot guarantee exactly the published metrics. Never combine overlapping time windows.

## Evaluate the bundled versions

```powershell
.\replay.ps1
```

This compiles the shipped scorer together with `Build.cs`, which builds earlier histories in chronological order. For each team it compares the three lanes with identical history available to both versions. The audit file contains pairs of scores in soul units. Each row of a prepared sample has 195 little-endian unsigned 32-bit values. The first three are match ID, start time and duration. The next 12 groups contain the player fields selected in `fetch.py`, ordered by team and lane. The current-game result is only used by the evaluation script.

## Fit a candidate

```powershell
.\replay.ps1 -Features
python train.py
python train.py --refit
```

The replay writes 54 profile features, the previous model's form score and a count of previous games with the same partner. The partner count was explored but excluded from the final model. Within-team ridge regression fits the 54 features plus two population effects and three faction-by-lane effects. Shallow trees fit the remaining player signal. The first command for training uses December 20 for fitting and December 21 for validation. The refit includes both days up to the cutoff, leaving December 22 untouched.

The candidate goes into this study directory. The app still uses the model files in `src`. For an exact C# versus LightGBM comparison, use a separate working copy, place the candidate `form.tsv` in `src` at the project root and run `.\replay.ps1` followed by `python evaluate.py`. This checks predictions against the Python reference model generated during that same fit. Keep a fresh later test period when changing the method further.
