# Lane Scout v5 evaluation

**In 111,821 held-out games, v5 picked the weakest enemy pair 45.0% of the time when both versions made a call. V4 got 42.6% right.** The new picker also sent players toward the strongest enemy lane less often.

## What counts as weak

For each pair, subtract the opposite pairâ€™s combined souls from its own combined souls at six minutes. The lowest of those three signed differences is the target, even if all three were ahead. Exact ties receive fractional credit. A random pick averages 33.3%.

The results describe the lanes that actually played. Changing lanes could change the outcome. No current-game performance, allied lane strength or final match result enters the prediction. This test cannot tell you how often swapping would have won your lane.

## Head-to-head comparison

Each game supplied one view from each side. Both pickers use the same sampled player history and skip calls when the best two ratings are less than half a point apart.

| On the same 200,217 calls | v4 | v5 |
|---|---:|---:|
| Picked the weakest lane | 42.61% | 45.00% |
| Picked the strongest lane | 24.76% | 22.49% |
| Picked a pair that was ahead at six minutes | 41.05% | 38.78% |
| Average soul difference for the chosen pair | âˆ’318 | âˆ’400 |

The improvement was 2.39 percentage points. An approximate 95% interval ran from 2.20 to 2.59 points with both views grouped by match. Repeated players and changes to the game add uncertainty. On the 53,177 calls where they disagreed, v5 hit 41.47% and v4 hit 32.46%.

Across all 223,642 perspectives, v5 made 212,822 recommendations and hit 44.82% on those calls. V4 made 210,093 recommendations and hit 42.31%. Forcing both versions to choose every time yielded 44.42% versus 41.92%.

## How to use the gap

A larger difference between the two lowest lane scores gave a better signal in the replay. The score itself is a relative rating.

| Minimum lead over the next choice | v5 calls | Weakest lane | Strongest lane |
|---|---:|---:|---:|
| 0.5 points | 212,822 | 44.82% | 22.59% |
| 5 points | 127,780 | 48.42% | 19.90% |
| 10 points | 62,431 | 52.64% | 16.95% |

With map side withheld, v5 hit 44.53% versus 42.60% across 199,868 shared calls. With just heroes, pairings and known map side available, it hit 39.79% versus 39.01% across 179,790 shared calls. On the 44,659 shared calls with at least one verified account lacking sampled history, it hit 43.62% versus 41.42%.

## Data and method

The replay used 786,554 distinct normal ranked or unranked games from the [Deadlock API data lake](https://deadlock-api.com/data-dumps). Games needed seven minutes of play, 12 distinct players and heroes, three two-versus-two lanes and valid six-minute soul records. The available windows ran from December 15 through December 22, 2026 UTC. Several requests timed out and two successful queries were capped. These are sampled histories, with no guarantee of representative ranks.

- December 15, 17, 18 and 19 supplied partial days of player history. V4â€™s existing aggregate hero, lane and duo estimates were kept as starting values.
- December 20 supplied 187,134 completed games for the first fit. December 21 was used to compare model choices. The final fit used 341,125 games from those two dates that finished before midnight UTC on December 22.
- December 22 from 00:00 to 20:00 UTC supplied the independent test. Weights stayed fixed throughout. Each previous game had to have a lower match ID, start within the previous seven days and finish before the game being predicted. Earlier completed games that day could therefore supply history.
- The C# scorer and an independent calculation using the fitted LightGBM model chose the same lane on every test perspective. Offline log replay and a public roster lookup also exercised the app. No new live game was played for this evaluation.

V5 compares lanes within the same enemy team. A regularized regression uses prior lane margins, hero experience, damage, deaths, denies, creep kills, shooting, past lobby averages and other past performance. A set of 140 small trees corrects remaining patterns in those estimates. The full model runs locally. The enemyâ€™s side contributes only when available. Past matches are grouped separately across all heroes and on the current hero.

The app requests up to 500 recent matches across the six accounts. A verified account with no games in a successful, uncapped search can receive the learned empty-history adjustment. Unresolved IDs and failed requests use a neutral player estimate. Missing detailed fields can use the previous basic calculation. The 90-day summary is for display. Public API delays, incorrect lanes, missing data, patches, parties and rotations can all change live performance.
