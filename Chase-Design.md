# Endless chase analysis and implementation plan

## Reference evidence

The recording contains 1,628 frames at 30 fps over 54.27 seconds and shows several separate attempts. I reviewed the full recording at one-second intervals, then stepped through contact and entry sequences at quarter-second intervals. Distances below are the in-game counter and restart on each attempt. They are rounded, and the camera follows the coin. Screen-space runner separation therefore indicates closing or falling behind, but cannot establish individual world speeds.

| Sequence | Direct observation | Estimate or interpretation |
| --- | --- | --- |
| Opening attempt, roughly 8–31 m | The coin has clear space and the runners are outside the frame. The first runners enter at the bottom around 33–38 m, spread across lanes, and diverge around the first props. | The coin covers 23 m in 2.5 s between the sampled 8 m and 31 m frames, about 9.2 m/s. Initial spawn depth, reaction, and acceleration cannot be inferred from their first visible frame. |
| Opening attempt, about 40–103 m | A log and nearby props stagger the crowd. Green and white runners close while other runners tumble or trail. A runner reaches the low coin near the fence and the counter freezes around 103 m. | The closest credible runner matters more than group size. Different initial offsets, path choices, or individual paces could all explain the changing order. |
| Short attempts, about 36–57 m | The coin loses forward progress briefly on a transverse log and then launches. Runners arrive on different trajectories, several ragdoll, and one of the remaining runners closes after the landing. The run ends at roughly 57 m. | Between sampled 36 m and 48 m frames spanning about 2 s, the coin averages roughly 6 m/s through the contact and launch. The rounded counter cannot reliably resolve an instantaneous speed. |
| Long attempt, about 98–125 m | Props repeatedly split the pack. Runners tumble at different times while at least one keeps advancing. The coin skirts or climbs obstacles before returning to its normal roll. | Neither a universal obstacle penalty nor a universal launch matches the footage. Angles, approach speed, and which runner meets the prop are useful tuning variables. |
| Long attempt, about 139–187 m | The coin steers repeatedly while one green runner is a persistent threat. The counter still advances about 10 m over a representative one-second steering sequence near 139–149 m. | Steering alone does not visibly impose a consistent speed tax. Turns can change the approach line and affect the next contact. |
| Long attempt, about 185–224 m | Progress briefly stalls around 187 m during a rock contact. A leading runner tumbles, pressure spreads out, and other runners enter from behind later. A final close interception near the right fence ends the attempt around 224 m. | Entrants establish that pursuit pressure is renewed visually. The video cannot establish whether they are spawned, recycled, or existing runners catching up. |

The visible pack closes and spreads repeatedly. A limited speed advantage is plausible when a runner has a clear line or the coin slows, but there is no evidence for a scripted global speed increase, a precise speed advantage, or a guaranteed catch. Lane changes are followed with visible lag and variation. The recording cannot distinguish delayed steering, input latency, and intentional prediction, or quantify acceleration, turning, recovery, or live spawn timers. Capture appears to follow a surviving runner reaching the coin while it is low and close. The exact hit geometry and whether each fallen individual rejoined cannot be confirmed.

## Existing Unity implementation

- **Coin.** RollingCoin integrates substeps no larger than 1/90 s, samples the Blender terrain, and sweeps against course props. Neutral speed is 9 m/s, brake floor 4.95 m/s, boost ceiling 11.25 m/s, and lateral target speed 8 m/s with 24 m/s² acceleration on the ground. Forward recovery uses 5 m/s². Lean follows horizontal input. Ordinary zigzags do not directly reduce forward speed. Contact type, normal, orientation, approach speed and traction affect launches, slides and temporary drag. The geometry is a swept sphere approximation to the wheel.
- **Pursuit.** RivalBrain samples coin X at three fixed reaction intervals. The pack shares fixed lateral handling. A distance-dependent catch-up bonus adds up to 1.4 m/s. At a gap of 0.68 m the requested forward pace switches branches. Runner assigns that speed and its lateral command directly each frame. This can make a wave surge uniformly and abruptly brake near the coin.
- **Waves and capture.** RunDirector spawns beyond the chase camera, uses groups of 5–7 and caps the live list at 32. Wave index controls new runners' pace and reaction, and the next spawn interval. Runners retire after around 19–21 s even when threatening. Capture already requires a visible runner to wind up and physically reach the coin. It should stay contact-based.
- **Obstacles.** Props stream in seeded patterns with recovery chunks. Runners overlap-test props, jump some logs and rocks, slowdown in soft plants, and can tumble after touching a fallen rival. Fixed look-ahead, jump eligibility and recovery windows yield few individual decisions. Ragdoll launch applies an upward and forward kick, and stand-up follows the simulated body.

## Proposed system and initial tuning

Use distance-based interpolated Inspector curves. Start the pace curve at 1.00 and use roughly 1.01 at 50 m, 1.025 at 100 m, 1.05 at 200 m, 1.075 at 350 m, and 1.10 at 500 m, with a 1.12 ceiling further out. Improve reaction, pursuit accuracy and navigation on their own curves. Increase wave frequency gradually from about 8.2 s toward 5.2 s and grow wave size from 5 to 7. Keep prop density, recovery chunks and the coin's movement limits at their current values while establishing a pressure baseline. Increase obstacle complexity later only if replay data shows that the current safe lanes are too repeatable.

Use seeded individual ranges, with initial base paces around 9.2–10.3 m/s, individual maximums, acceleration around 2.8–4.5 m/s², deceleration around 5.5–8 m/s², varied turning, reaction around 0.2–0.6 s, and typical tumble times around 1.1–2.1 s before a recovery phase. The leading runner can maintain contact pressure through smooth deceleration instead of matching a different target speed instantly. Use slightly predictive, delayed intent on accurate runners and keep less accurate runners susceptible to feints. Test obstacle look-ahead along the runner's actual heading. Let some jump, some steer around a blocked lane, and others react too late. Add light local separation, retaining secondary tumbles only on meaningful moving-body collisions.

Compute pressure from the nearest viable threat with lateral and height awareness. Also record average gap, relative speed, a time-to-reach estimate when closing, crowd state counts, recent tumbles and coin slowdowns, elapsed time and travel. Apply hysteresis across Low, Medium, High and Critical states. Treat pressure as telemetry by default. Allow an optional small delay to the next reinforcement after multiple recent tumbles, with the delay bounded and no influence on existing pursuers, capture, or player speed. A fallen group should naturally reduce pressure even with adaptive spawning disabled. Retire distant, offscreen runners without moving them to a new location or giving a close leader an arbitrary expiration.

## Unity architecture and expected result

GameBootstrap exposes a serializable ChaseTuning group with progression curves, wave settings, individual ranges, pressure thresholds, and debug options. RunDirector owns wave scheduling, capture and telemetry. RivalBrain picks delayed pursuit and obstacle decisions. Runner applies acceleration, steering, body impacts and recovery. A small ChaseDebug component displays an F3 overlay and can graph recent leading gap and pressure. The player controls, Camera, prop visuals and underlying coin motion remain the baseline.

The current chase advances in wave-sized increments with similar handling inside each archetype. The proposed chase should open with forgiving spacing, then produce individual leaders, near escapes, visible drops in pressure after tumbles, and gradual reinforcement. Difficulty should come from more credible approaches and fewer extended empty stretches as well as a modest pace increase.

## Validation plan

Compile in Unity and run scripted Play Mode checks for curve continuity, individual speed caps and acceleration, lateral reaction, neutral and full-brake coin motion, ordered spawn progression, offscreen retirement, capture, pause and retry. Cover direct and glancing prop impacts, obstacle avoidance, recovery at the ragdoll location, secondary impacts, and telemetry switching through the four states. Use seeded straight, boosted, zigzag, and brake scenarios and record gap and pressure traces. Compare the first useful warning, longest low-pressure stretch, close approaches, cause of capture and recovery after obstacles. Device playtesting is still needed to judge control comfort, perceived fairness and replay variety.


## Tuning decisions after the first Play Mode pass

The first seeded pass with the new pursuit model but the old route and opening spacing reached High pressure at 246 m while coasting straight. Holding boost straight reached High at 454 m, after the script braked. Those runs showed that smoother acceleration alone did not solve the long, clear center line.

The final tuning tightens the opening formation while keeping its upper bodies below the bottom of the frame. Rivals enter at a 4.2 m/s jog and still accelerate through their own limits. Beginning after 105 m, selected existing hard props move toward the center, leaving shoulder routes on both sides. The center challenge interval decreases from roughly 115 m to 70 m. Prop count and the authored relief chunks stay the same. Reaction, pursuit accuracy, avoidance, pace, wave cadence, wave size and the center challenge interval each have their own distance curve. Recovery remains an individual trait so a familiar obstacle still buys predictable relief.

The coin's programmed acceleration implies roughly 0.67 s to reverse from full left to full right on level ground and about 6 m of forward travel at neutral throttle in that time. The nominal turn radius just after full steering begins is about 3.4 m at 9 m/s on flat ground. These are controller estimates, not measurements from the video. There is no separate sharp-turn speed tax. Prop traction and the 5 m/s² forward recovery already give sloppy entries a natural cost.

In the Game scene, select the object with **GameBootstrap** and expand **Chase Tuning** for settings. **F3** toggles the telemetry overlay, and **F4** toggles the rolling gap and pressure graph. **Show Debug** and **Show History** expose both controls to Inspector-only testing. Setting **Earned Relief Delay** above zero adds at most one second to a future wave after a nearby multi-runner tumble, with an eight-second cooldown. The default is zero, so pressure states are diagnostic.


## Final scripted validation

Unity 6.3.17f1 Play Mode ran three scenarios with seeded course 16079 in an isolated project copy. The check exercised the pressure state thresholds and hysteresis, curve continuity through 720 m, individual speed caps, forward acceleration, opening and reinforcement spawning, retirement, pause, physical capture, and a separate hard-hit ragdoll recovery fixture.

| Scenario | Result |
| --- | --- |
| Coasting straight | First sampled Medium pressure at 81 m. The first central prop contact was at 131.6 m. Nearby tumbles began at 137 m. The nearest capable runner's sampled gap increased from 5.8 m at 135 m to 18.1 m at 144 m, and pressure fell from Medium to Low. The chase rebuilt to High around 253 m and ended on contact at 289 m. |
| Boosting with scripted obstacle avoidance, then braking | Reached six waves, retired 13 runners, and peaked at 23 tracked pursuers. Braking reached 4.95 m/s. The run ended on hand contact at 451.6 m. |
| Boosting straight | The first central prop interrupted the clear line at 131.5 m. Steering and the collision response determine how much time that costs. |

Peak measured runner acceleration was 4.37 m/s² in the scripted runs. These are individual seeded examples, not a difficulty distribution. The headless run did not verify portrait presentation or physical touch input. A Unity Search indexing exception appeared during headless editor startup, outside the chase code. It did not interrupt the gameplay checks.


## Player-feel pass (Dec 3)

The chase simulation already met the brief. What the player could see did not: pressure existed only in the F3 overlay, escapes were not acknowledged, the record was hidden until the result card, and "Caught!" never said why. This pass adds a presentation layer on the existing telemetry, plus two fixes. Controls, camera, coin handling and runner tuning are unchanged.

| Goal | Change |
| --- | --- |
| Nervous when the crowd is close | A warm glow along the bottom edge follows the nearest capable threat: 0 beyond about 15 m, rising to full at the Critical gap, and pulsing red at Critical. It rises fast and fades slowly so relief reads as an exhale. Toggle and strength: **Danger Glow**, **Danger Glow Strength**. |
| Satisfied after an escape | A danger spell counts as an escape once the nearest threat came within **Escape Danger Gap** (7.5 m) and pressure then holds Low for **Escape Confirm Seconds** (0.6 s). Within **Close Call Gap** (3 m) shows "Close call!", otherwise "Shook them off!", with petals. The result card shows escape and close-call counts. |
| Motivated to beat the best | A glowing line and two flags across the course mark the saved best distance (**Show Best Marker**). The HUD shows "Best N m" and switches to "New best!" when passed. |
| Failure feels earned | The result card names the cause: the prop clipped in the last 2.5 s, sustained braking, or the runner type that made the catch. |
| Bounded breathing room | If no capable runner is within **Quiet Gap** (22 m) for **Quiet Reinforce Seconds** (7 s at 0 m easing to 3.5 s at 500 m), the next wave is called early. It still spawns off-screen at normal pace, with no teleport and no speed boost. |
| Telemetry bug | Pressure ignored runners that were mid-vault, slowed by a bush or standing up, so it could read Low while a runner leapt a log right behind the coin (seen at 512 m in a test, caught on the next sample). Only ragdolls are excluded now. |

Bot validation in live Play Mode (random seeds). The bot coasts, boosts while pressure is Medium or higher, and never dodges:

| Run | Result |
| --- | --- |
| Coasting, no input | Medium 78 m, High 120 m, caught 139 m. Glow 0.03, 0.23, 0.53, 0.82. Cause "Clipping a hay bale cost you the lead" matched the replay. |
| Escape bot before the quiet-field rule | Escape at 164 m was followed by about 150 m (about 14 s) of Low after the next wave also tumbled. |
| Escape bot, final | 784 m, 3 escapes, 2 close calls. Relief after the first escape was about 73 m. From 488 m to 650 m the nearest threat stayed 6–9 m back. A 13-runner pile-up at 720 m still left one survivor holding High pressure. Caught at 784 m by a sprinter. |

Still needed: on-device touch playtests to tune glow strength and escape thresholds by feel, and audio (rising footsteps or a heartbeat at High/Critical) as the second danger channel.


## Reference-model rework (Dec 3): out-turn, don't outrun

A zero-input run reached 492 m. The coin slid around props or launched over them by itself, the course had only two or three props per 40 m (mostly on the shoulders), and nothing punished a straight line. The chase was rebuilt on the measured "Runaway Cheese" model, adapted to the coin and the portrait track. Every number is on **GameBootstrap > Chase Tuning**.

| System | Now |
| --- | --- |
| Coin | Starts from rest. 9.48 m/s top, 9.90 holding up, 7.0 braking, forward accel 6.5. Sideways 4.5 m/s at 22 m/s². Full sideways speed costs 0.33 m/s of top speed. Hard props bounce: restitution 0.28 (9.5 m/s head-on goes to -2.7 m/s) and 80% kept along the surface on a glancing hit. Bushes drag 6 m/s² down to a 1.5 m/s crawl. No auto-slide, no auto-launch. Above 0.8 m off the ground the coin cannot be caught. |
| Chasers | Target = coin speed + (1.3 + 0.0005/m), capped at 10.4 + 0.001/m. Accel 7, sideways 3.2 m/s at 15 m/s². +3 m/s when more than 10 m back. Respawn 22–26 m behind at the coin's speed when more than 30 m back. They fan out to ±3 m when far and funnel onto the coin's line within 2 m. A chaser ahead of the coin stops and walks back at 1.5 m/s. Notice skill 0.3–0.9, fixed per chaser and prop, with 6 m look-ahead. Bush speed 55%. |
| Count | 6 at the start, standing 3–4 m behind and waiting 1 s. One more per 100 m, up to 12. No dives in the first 3 s. |
| Dive | Within 3 m behind (or waiting ahead as the coin arrives) and 2.2 m sideways. A 0.2 s crouch (Windup pose), then a ragdoll leap aimed 0.42 s ahead with 70% of the coin's sideways motion. A catch is any hand, arm, head or torso touching the coin within 0.77 s. A miss costs 1.0–2.6 s down, 0.6 s getting up and a 0.8 s cooldown, and shows "Dodged!". |
| Catch | 0.25× slow motion for 2.2 s with the camera zooming in (6.5 m back, FOV 52), then the result card. |
| Course | CoursePlanner: random 4 m strips from 25 m. Obstacle chance 0.6 rising to 1.0 by 200 m; second-obstacle chance distance/600; both × DensityScale 0.68 for this 11 m track. Mix: rock 30, bush 25, log 25, bale 20. Logs lie across the track. Fairness guard: no overlaps and a 2 m clear lane through hard props in every strip. The starting lane is clear of hard props until 70 m as a tutorial window. Set pieces (Trip wire, Log gate, Slalom from 120 m, Bush funnel from 120 m, Bale wall from 250 m) alternate with breathers of 60 m easing to 38 m. |
| Feedback | "Trip!" chains, "Dodged!", danger glow (faded in over the 3 s no-dive opening), escapes (now require every chaser, including fallen ones, to be outside 7.5 m), best marker, catch cause ("Head-on into a rock", "Going straight lets them catch you: cut sideways!", and so on). |
| Removed | The wave system, pace and quiet-reinforcement curves, centre challenges and the windup-reach capture. Their roles are covered by respawn, catch-up, chaser count and the dive. |

Validation in live Play Mode with random seeds. `AutoPilot` is a test-only component: it picks the clearest lane every 0.22 s and cuts away from crouching chasers after 0.22 s.

| Run | Result |
| --- | --- |
| Zero input (3 runs, with tutorial lane) | First dive at 72–87 m (8.9–10.6 s). Caught at 72, 80 and 90 m. |
| Zero input before the tutorial lane | Caught at 25–43 m by the first centre prop, too early for onboarding. |
| AutoPilot (5 runs) | 198, 212, 316, 441 and 509 m. Up to 6 dodged dives and 2 escapes per run. Losses followed head-on or near-head-on hits (coin speed -0.9 to 3.4 m/s at the catch). Typical arc: Medium early, High by about 80 m, dodge, escape to Low, rebuild with more chasers. |
