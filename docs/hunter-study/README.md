# What does the hunter do with the invitation?

**Start with the last column.** The knight checks the seal by touch. The duelist holds the page up to the light. Both received the same commission. One wants to keep a promise, the other wants to test a claim. Cover the helmets and follow the empty hand back through the other three drawings.

![A knight protects a letter case throughout a low thrust. A duelist leads with the point, opens the off arm and finally raises the letter.](poses.svg)

[Full-size editable pose sheet](poses.svg) · Original concept sketches. Columns 2 and 3 sample the third strike. Column 4 is a separate quiet moment after danger has passed. No new combat state, equipment or story fact is implied.

The [world outline](../worldview.md) already gives us a useful contradiction. The village needs a monster hunter, yet killing the castle's chief monster alone cannot make the castle disappear. The invitation claims that humans summoned it. **How much does the hunter trust the person who sent the letter?** That question can shape the person before we know the sender or the summoner.

## Why the current pair feel interchangeable

The [look selector](../../game/Assets/_Project/Runtime/Presentation/HunterLook.cs) offers two presentations of one player. Whether the fiction needs one person or two is open. Compare these local Astra sheets in `game/Recordings/Phase3C-Astra/` from the [capture tests](../../game/Assets/_Project/Tests/PlayMode/ForestCaptureTests.cs).

| Look at | What survives at play size | What to change first |
| --- | --- | --- |
| `10_run` and `52_duelist_run` | The red crest and cream coat separate well. In both runs the torso pitches forward, the fist pumps and the bright blade crosses the rear hem. The duelist's blade almost disappears into the cream tail. | Give the empty hand a task. Open a gap between the coat and the saber before adding surface detail. |
| `51_duelist_idle` | The hat and high collar leave a small strip of face. Both gloves gather near the waist. | Use brim angle and the triangle between arm and ribs to show attention. Tiny facial acting will be hard to see. |
| `20_strikes` and `53_duelist_strikes` | Both finish with the same broad lunge and backward sweep of the free arm. The knight hits a goblin and the duelist hits air, so the flashes and exact sample frames differ. | Compare a matched miss next. Look at the shoulder, elbow and back knee with trails off. |

[HunterPoser](../../game/Assets/_Project/Runtime/Presentation/HunterPoser.cs) explains the resemblance. Both use the same guard, stride, cuts, thrust, dodge and recovery. The crest, feather and ponytail have separate follow-through. The broad fur tufts and rigid coat panels also reveal the construction, especially where the arms meet the torso. A more detailed material can help separate surfaces. It cannot decide where the hunter looks.

## What the developers described

### Bloodstained · a rule of the world changes what a person wears

In [Game*Spark's 2015 interview](https://www.gamespark.jp/article/2015/05/21/57133_2.html), Koji Igarashi traces Miriam's design from encroaching crystals to stained glass and a rose shape where the spread is contained. The costume exposes the crystals. Armor gives her a fighting silhouette, with less weight on the right arm. Gebel's crystal distribution provides a second reading of the same condition. These were early design intentions. The interesting question for our art is which visible difference **has a cause**.

The [weapon development clip](https://www.youtube.com/watch?v=RLUmih6PlIs) has [accompanying notes reproduced by oprainfall](https://operationrainfall.com/2016/08/09/new-bloodstained-video-showcases-weapon-animations/). The team used a one-handed horizontal swing as a reference for speed, power and range. A long spear thrust offered reach at a cost on a miss. That makes the silhouette a promise to the player. Our two looks share reach, so the sheet gives them the same tip target and varies how the body gets there.

### Octopath Traveler · give two people the same task

In [Famitsu's interview with Naoki Ikushima](https://www.famitsu.com/news/201807/17160714.html), the cast all walk on the package illustration. Ophilia looks toward her companions while Therion checks behind him. A single change of attention carries character. Ikushima also designed Tressa in the context of the merchants and objects around her. For us, the strongest equivalent might be two reactions to one letter in the same patch of forest.

[Gamer's art-team interview](https://www.gamer.ne.jp/news/201808010002/) describes adjusting Olberic's raised collar and blunt sword tip at sprite scale, and increasing saturation for small in-game figures. Keep the knight's collar above the shoulder but below the visor. Give the duelist a strip of light below the brim and dark glove against cream. Judge both in the forest.

For the sequel, [director Keisuke Miyauchi describes six distinct movements in a six-cut skill](https://www.famitsu.com/news/202209/14275646.html). [Producer Masashi Takahashi describes a hunter aiming, leaping, landing and turning for a last shot](https://dengekionline.com/articles/151745/). Each beat changes what the body is doing. In real-time combat we can use that idea within the available input windows.

## Two directions to try on either look

| Beat | A · Protect the original | B · Test the claim |
| --- | --- | --- |
| Shape and material | A low wedge from visor to lead knee. Break the round fur collar into two broad planes. A folded leather case sits inside the free elbow. Repeat its diagonal once on the brass shoulder edge. | A long line from brim to point. Cut back the forward coat panel and let the darker lining separate the rear panel from steel. Repeat the opened fold in the split hem. |
| Stop, listen, run | The visor turns first. The body closes around the case. Keep the blade low outside the rear knee and the empty arm close on the run. | The point stays toward the open road as the head checks the treeline. Carry the weapon hand farther from the hip. Let the rear hem trail below the blade. |
| Downcut → rising return | Let the shoulder cover the chin on the way down. Push up from bent knees, with the free hand still close. | Start with the wrist. Let the elbow open on the return and the empty arm counterbalance. Keep the gaze level under the brim. |
| Thrust → miss | Compress, drive through the rear leg, then bring the shoulder back over the case. | Draw the hilt higher, send the hand first, then draw the point straight back while watching the target. |
| Dodge → settle | Fold over the ribs and come out checking the road ahead. | Slip under the threat, keeping the brim level. Turn the wrist back toward the target first. |
| Quiet moment | The thumb finds the seal without opening the case. | Hold the page against the light. Leave what the hunter sees unresolved. |

The case, seal and suspicion are proposals. If these are two outfits for **one person**, keep one habit across both, such as touching the fold before looking up at the castle. Adapt the elbow to armor or cloth. If these are **two people**, try swapping the attitudes. An armored skeptic and a duelist who protects a letter are equally plausible. Pick the pairing that best fits the next story sketch.

## The smallest playable check

Use the [Hunter prefab](../../game/Assets/_Project/Forest/Prefabs/Hunter.prefab) and [combo rules](../../game/Assets/_Project/Runtime/Combat/ComboChain.cs) as constraints. Times in seconds are relative to each strike's start.

| Strike | Startup | Active | Recovery | Earliest queued continuation |
| --- | ---: | ---: | ---: | ---: |
| Downcut | 0.06 | 0.10 | 0.18 | 0.20 |
| Rising return | 0.06 | 0.10 | 0.18 | 0.20 |
| Thrust | 0.10 | 0.12 | 0.30 | Ends at 0.52 |

An early link leaves **0.04 s of recovery** on either cut. Put the habit in the guard and loading pose. Leave the paper until a safe story beat. Never require the player to wait for it.

1. On one existing model, compare both guards and one grounded finisher in the same camera. Keep the rig, blade, speed, hitboxes, input and XY root fixed. The drawings are targets for posing, with no measured joint or weapon fit.
2. At 1080p and 720p, hide the labels, crest or feather and trail. Check whether a viewer can tell which hunter shields something and which measures distance. If the answer depends on the hat, change the elbow and weight first.
3. Compare a hit and a miss, a buffered chain, a turn, a dodge, a look switch and retry. Check the tip in the active window, planted boots and arrow visibility. Recheck against the dark trunk and open mist. No Unity trial has run for these poses.

For the next story pass, one concrete moment will resolve more than a biography. What does the hunter do with the invitation when the first monster falls and the castle is still there? The answer can discard both drawings.
