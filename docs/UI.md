# Interface

Owner, first: "straight out of Wizard of Earthsea. Organic, humble, but full of potential and magic", "nothing should look like it was done by a computer". Owner, on the first sheet: "Way too wordy. Simplify. Make it feel real, organic", and loading "a smoky animation, mythical. With a short poem or wisdom that alludes to awakening." Then: "you can have a bit of wisdom or mysterious ancient lines of text. The smoke should morph and into your current view." Only the feeling is taken: no name, art, text or layout from any book, game or film.

Prototype: `tools/ui/index.html` (plain HTML, canvas, one WebGL shader; no build step). Pictures: `node tools/ui/shots.mjs` writes `docs/ui/*.jpg`. Film of the loading: [`ui/loading.webm`](ui/loading.webm).

![Six moments: the island in the smoke, then the smoke becoming the hut](ui/loading.jpg)

## Rules

1. **Almost no words.** Out of doors and indoors there are none. The whole game holds one hint, once: "Touch and stay."
2. **Words sit on smoke, a dark wall or mist.** No panels, boxes, bars, icons or badges. Paper appears only where something truly is on paper: the chart.
3. **Pictures before words.** A choice is shown as the thing itself or a dab of its colour; a word is used only where no picture can say it.
4. **Nothing pretends.** What is not yet real is a dark shape, never a cartoon of the real thing.
5. **Upright.** Portrait is the design: one thumb reaches everything, and the walker has more lane ahead. Landscape works and is laid out, but nothing depends on it.

## The screens

| | |
|---|---|
| First launch ([01](ui/01-first-launch.jpg)) | The name, one line, "Begin here", and the smaller "Begin elsewhere" (two numbers, north and east). On dark smoke. |
| Permission ([02](ui/02-permission.jpg)) | The phone's own question. Our one sentence is its purpose text: "The map is asked only for your neighbourhood. Where you stand stays on this phone." The build must keep that true: the map request is rounded to the neighbourhood and the exact position never leaves the phone. |
| Arriving ([03](ui/03-loading-dark.jpg) [04](ui/04-loading-mountain.jpg) [05](ui/05-loading-shore.jpg) [06](ui/06-loading-hearths.jpg) [07](ui/07-loading-becoming.jpg); far from home [25](ui/25-far-smoke.jpg) [26](ui/26-far-becoming.jpg) [27](ui/27-far-arrived.jpg)) | Below. |
| Failure ([08](ui/08-loading-failed.jpg)) | "The map cannot be reached." and "Try again". The smoke keeps what was made. |
| Indoors ([09](ui/09-indoors.jpg) [10](ui/10-indoors-attending.jpg)) | First person, no words: a render of the hut. Touch the door to go out, the cloak on its peg to change your figure. |
| Figure ([11](ui/11-figure.jpg) [12](ui/12-figure-other.jpg) [23](ui/23-figure-landscape.jpg)) | Shown the first time you touch the door. A dark shape in your own doorway, from behind, the fire along one side. Two words (girl, boy), small shapes for hair and clothes, dabs for hair, dye and skin, one action. |
| Outdoors ([13](ui/13-outdoors.jpg) [14](ui/14-outdoors-hint.jpg) [15](ui/15-outdoors-attending.jpg) [20](ui/20-outdoors-landscape.jpg)) | From above, your figure walking, and one hand-drawn ring. Touch walks; touch and stay attends (the edges of sight draw in, the place itself answers); two fingers draw back towards the chart. |
| The ring ([16](ui/16-leaf.jpg)) | Three words: Chart, Figure, Settings. |
| Settings ([17](ui/17-settings.jpg) [18](ui/18-settings-large-plain-left.jpg)) | One screen, no explanations: Words (four sizes of "a"), Letters, Motion, Touch, Hand, Sound, Tick, Nights, "Forget this place", credits, Back. |
| Adrift ([21](ui/21-adrift.jpg) [22](ui/22-adrift-returning.jpg)) | Below. |

## Arriving: the smoke, the words, the view

A full-screen smoke, drawn live by one fragment shader (`tools/ui/js/smoke.js`): a field bent through itself twice and carried slowly upward, lit from low on one side, with a fine grain. Its noise is computed in the shader, so there is no texture to repeat.

- **Progress is the island and nothing else.** The build's true progress (0 to 1) is the only input. The great mountain gathers first, then the nearer ridges, then shore and sea, and last a few hearths, all as thicker or thinner smoke. No bar, count, stage name or minutes.
- **The smoke becomes the view.** Nothing is wiped away or faded across. The place you arrive at is given to the shader as a picture; the moving smoke first takes on its great lights and darks (door-light, fire), carried by the same drift, then the shapes stop moving and sharpen, no two parts at the same moment, and the last wisps leave by the brightest opening and under the roof. It takes any picture, so it serves any place: the same smoke, with no island in it, covers a reload when you travel far from home (owner: "Ok to reload if outside your neighborhood").
- **The words.** One piece for each arrival, taken in turn, slow in, slow out, gone before the view is clear: twelve for home (three short poems of waking and nine fragments of something older than the village) and five for arriving far away. All are written for this game (`HOME` and `FAR` in `smoke.js`).
- **Screen readers** get one quiet status that changes five times. The words are ordinary text.
- **Less motion** (the phone's setting, or Motion: gentle): nothing drifts; the view comes out of a still blur ([24](ui/24-loading-gentle.jpg)).
- **Map credit.** "© OpenStreetMap contributors" stays small at the foot while the map is being used, and again in Settings: the credit should be where the data is used and readable without hunting. This is my reading of OpenStreetMap's attribution guidance, not legal advice.
- If the phone cannot keep 30 frames a second the smoke is drawn coarser, never slower.

## Adrift

Owner: "when one travels beyond their world on the map, it should say you have drifted off course and might be lost" and "give them the option to look over their home".

Past the edge of your own world the chart goes to smoke, closing from the far side; home is the last thing left clear. When you are more than half adrift one line gathers at the foot, "You have drifted off course. You might be lost.", with one action, "Look over your home". Travelling back in clears it. No box, no icon, no second button. The zoom helper owns the chart and gives two things: how far adrift (0 to 1) and the look-over-home call. Here both are acted: the sheet is a stand-in, and a dragged finger stands in for travelling.

## Type and colour

IM Fell English and IM Fell Double Pica for the old letters, Atkinson Hyperlegible for plain ones (all SIL OFL 1.1, in `ASSETS.md`). Every word is mist `#f1ead8`; what is not chosen is `#cfc6b2`. What you chose is underlined by a nib stroke that is never the same twice. Contrast measured from the pictures (text against the 90th-percentile background behind it): words in the smoke 12:1, credit 9:1, settings 11:1, hint about 6:1, adrift 14:1.

## Reach

Text in four sizes (settings still fit one screen at the largest), plain letters, gentle motion, left or right hand, a steadier reading of touch (longer hold, more slack), every target 44 points or more, every choice a labelled radio button.

## What is placeholder, and what is not proven

- Indoors is one still render of the hut (`tools/ui/img/hut.jpg`), with only the fire's light breathing. The village painting, the walking figure, the figure shape and the chart sheet are placeholders painted in the browser. The island in the smoke is the same each time; in the game its outline should come from the island being made.
- The smoke runs at about 5 frames a second in the headless test browser, which has no graphics chip. It has not been run on an iPhone, and has to be rewritten as a Unity shader.
- Sound, the tick in the hand and lighter nights are kept as settings but do nothing here. The permission alert is a stand-in for the phone's own.

**Map credit.** "© OpenStreetMap contributors", with the link to openstreetmap.org/copyright, shows briefly in the loading smoke and stays on the help page; never over the sky view (owner). The licence asks for a visible credit. The foundation's 2020 drafts for games accept a start-up screen plus a credits page; check the adopted text before release.
