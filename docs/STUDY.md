# Decision study

1000 simulated tests per row. Validation seeds, kept apart from tuning.

### Full

| Simulated player | Try | Keep | More data | False change | Near the true best | Mean ratio |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Clear optimum, 25% faster | 93 % | 1 % | 6 % | 0.0 % | 100 % | 1.27 |
| Clear optimum, 25% slower | 95 % | 1 % | 4 % | 0.0 % | 100 % | 0.79 |
| Modest optimum, 20% faster | 41 % | 7 % | 52 % | 0.0 % | 100 % | 1.20 |
| Clear optimum, uneven player | 66 % | 2 % | 32 % | 0.0 % | 100 % | 1.27 |
| Flat performance | 2 % | 60 % | 39 % | 1.7 % | 41 % | 1.12 |
| Noisy tie | 7 % | 47 % | 46 % | 6.5 % | 29 % | 1.08 |
| Already at the best | 0 % | 76 % | 23 % | 0.4 % | 100 % | 1.04 |
| High miss rate | 1 % | 58 % | 41 % | 1.1 % | 9 % | 0.99 |
| Learning during the test, flat | 2 % | 60 % | 38 % | 1.7 % | 41 % | 1.08 |
| Fatigue during the test, flat | 2 % | 60 % | 39 % | 1.7 % | 24 % | 1.02 |
| Outliers, flat | 3 % | 54 % | 43 % | 3.3 % | 39 % | 1.04 |
| 15% interrupted blocks, flat | 2 % | 57 % | 41 % | 2.2 % | 45 % | 1.03 |
| Faster scores better, accuracy falls | 0 % | 99 % | 1 % | 0.0 % | 100 % | 1.15 |
| Best is beyond the range, faster | 99 % | 1 % | 0 % | 0.0 % | 0 % | 1.40 |
| Skills disagree | 0 % | 77 % | 23 % | 0.4 % | 100 % | 1.04 |

### Full, taking every offer of more pairs

| Simulated player | Try | Keep | More data | False change | Near the true best | Mean ratio |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Clear optimum, 25% faster | 99 % | 1 % | 0 % | 0.0 % | 100 % | 1.27 |
| Clear optimum, 25% slower | 99 % | 1 % | 0 % | 0.0 % | 100 % | 0.79 |
| Modest optimum, 20% faster | 73 % | 9 % | 17 % | 0.0 % | 100 % | 1.20 |
| Clear optimum, uneven player | 88 % | 2 % | 10 % | 0.0 % | 100 % | 1.27 |
| Flat performance | 3 % | 85 % | 12 % | 3.1 % | 42 % | 1.11 |
| Noisy tie | 9 % | 67 % | 24 % | 9.0 % | 36 % | 1.06 |
| Already at the best | 1 % | 96 % | 3 % | 0.5 % | 100 % | 1.02 |
| High miss rate | 3 % | 87 % | 10 % | 2.9 % | 38 % | 1.04 |
| Learning during the test, flat | 3 % | 85 % | 12 % | 2.9 % | 45 % | 1.03 |
| Fatigue during the test, flat | 3 % | 85 % | 12 % | 2.8 % | 29 % | 1.06 |
| Outliers, flat | 5 % | 80 % | 15 % | 5.2 % | 44 % | 1.03 |
| 15% interrupted blocks, flat | 4 % | 85 % | 11 % | 3.6 % | 47 % | 1.06 |
| Faster scores better, accuracy falls | 0 % | 100 % | 0 % | 0.0 % | 100 % | 1.15 |
| Best is beyond the range, faster | 99 % | 1 % | 0 % | 0.0 % | 0 % | 1.40 |
| Skills disagree | 1 % | 96 % | 3 % | 0.5 % | 100 % | 1.05 |

### Quick

| Simulated player | Try | Keep | More data | False change | Near the true best | Mean ratio |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Clear optimum, 25% faster | 53 % | 5 % | 42 % | 0.0 % | 100 % | 1.15 |
| Clear optimum, 25% slower | 60 % | 4 % | 36 % | 0.0 % | 100 % | 0.85 |
| Modest optimum, 20% faster | 14 % | 13 % | 74 % | 0.0 % | 100 % | 1.15 |
| Clear optimum, uneven player | 39 % | 12 % | 49 % | 0.0 % | 100 % | 1.15 |
| Flat performance | 3 % | 30 % | 67 % | 3.0 % | 47 % | 0.99 |
| Noisy tie | 12 % | 28 % | 60 % | 12.4 % | 42 % | 0.98 |
| Already at the best | 0 % | 71 % | 29 % | 0.2 % | 50 % | 1.00 |
| High miss rate | 3 % | 29 % | 68 % | 3.2 % | 59 % | 1.03 |
| Learning during the test, flat | 2 % | 29 % | 68 % | 2.4 % | 50 % | 1.00 |
| Fatigue during the test, flat | 3 % | 30 % | 67 % | 3.0 % | 47 % | 0.99 |
| Outliers, flat | 4 % | 29 % | 67 % | 4.5 % | 49 % | 1.00 |
| 15% interrupted blocks, flat | 3 % | 28 % | 69 % | 2.9 % | 45 % | 0.98 |
| Faster scores better, accuracy falls | 10 % | 53 % | 37 % | 0.0 % | 100 % | 1.15 |
| Best is beyond the range, faster | 70 % | 7 % | 23 % | 0.0 % | 0 % | 1.15 |
| Skills disagree | 0 % | 71 % | 29 % | 0.2 % | 50 % | 1.00 |
