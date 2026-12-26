# How accurate is Lane Scout?

Lane Scout picked the weakest pair **45%** of the time in the head-to-head test. A random choice averages 33%.

For each enemy pair, subtract the opposite pair's combined souls from theirs at six minutes. The lowest difference is the target. This measures the lanes that played. It cannot tell you what would have happened if you swapped.

| On the same 200,217 calls | v4 | v5 |
|---|---:|---:|
| Picked the weakest lane | 42.61% | 45.00% |
| Picked the strongest lane | 24.76% | 22.49% |
| Picked a pair that was ahead at six minutes | 41.05% | 38.78% |
| Average soul difference for the chosen pair | -318 | -400 |

When the gap between the two lowest ratings reached 10 points, Lane Scout picked the weakest pair **52.64%** of the time across 62,431 calls.

## Test conditions

The [Deadlock API](https://deadlock-api.com/data-dumps) sample included 786,554 games. The final fit used 341,125 games that started on December 20 or 21, 2026 UTC and finished before December 22. The test used 111,821 separate games starting on December 22 before 20:00 UTC, viewed from both sides.

Both versions skipped close calls. Across all 212,822 calls v5 made, it hit 44.82%. Missing history, patches and incomplete sample windows can affect results.

[Replay the study](../tests/replay/README.md)
