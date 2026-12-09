# Let's Make A Product! (working title): design document

*A product development studio sim: take physical products from a hunch to the shelf and beyond. Built on the
Let's Open A… engine. Draft for the owner, December 2026.*

---

## 1. The pitch

You start as a lone product designer with a laptop and a cheap 3D printer in a spare room. Clients bring you
half-formed ideas; you also dream up products of your own. Take each one through research, concepts, prototypes,
testing, tooling, manufacture, shipping and launch, then keep it alive: fix what customers complain about, take
cost out, bring out the version 2, build a product family. Grow the spare room into a studio with a workshop, a
test lab and a team.

**The heart of it, straight from Orion's own process:** every stage ends with *evidence that it is safe to move on*.
You can always rush ahead (it saves time and money now), but every shortcut leaves a hidden **risk** in the
product that surfaces later, when it is far more expensive to fix: a snap-fit that breaks on drop test after the
tooling is cut, a target price nobody checked, a certification failure a week before launch. The game is about
learning, through play, that *better choices now prevent expensive reversals later*.

It belongs to the same family as the time-and-team management sims where you staff a small studio and ship
products one after another. It is our own game, with its own systems, names and art. Nothing is borrowed from any
existing title.

## 2. Why this game, for this arcade

- **It's Orion's world.** The stages, the pitfalls and the language come from `oriondesign.xyz`: Discover,
  Define, Concept, Prototype, Verify, Industrialise, Launch, plus what happens after launch. Someone who plays it
  for an evening understands why a product designer asks the questions Orion asks. It is a playable brochure that
  is fun in its own right.
- **It reuses the engine.** The studio is a premises: building, furniture, staff, wages, morning events, goals,
  trophies, daily challenge, scenarios, the hands-on bar, season reviews and the test kit all carry straight over
  from the Let's Open A… series. What's new is the *project pipeline* instead of a queue of customers.
- **It has a long tail.** Products stay on sale, earn, wear out their welcome and need attention, so the game keeps
  giving decisions long after the first launch.

## 3. The core loop

```
 Idea / client brief
   → Discover → Define → Concept → Prototype → Verify → Industrialise → Launch → Look after it
        ↑                     ↑            ↑                                         │
        └──── re-do a stage, or go back a step when the evidence says so ────────────┘
                                                        → version 2, cost-down, product family
```

A **project** is one product moving through the stages. Each stage:

1. **Assign people** (the right skills matter: a researcher in Discover, an engineer in Verify).
2. **Spend days and money.** Work fills the stage's progress bar and builds **evidence**.
3. **Gate.** The stage shows its question and its *ready to move on when* test, with an **evidence meter**.
   - Move on when the meter is full: no new risk.
   - Move on early: the gap becomes **risk cards** hidden in the product. Some fizzle out; most turn up later.
   - Go back a stage, or **re-do** this one with different people, when the evidence is bad news.

Several projects run at once (one per team as the studio grows), so the day is about juggling people, money and
deadlines across them. Time passes in days. A project takes weeks to months of game time; a career runs years.

## 4. The stages

Each stage is a different kind of play, so the game never becomes one long progress bar.

| Stage | Question (Orion's words) | Play | Evidence comes from | Typical shortcut risks |
|---|---|---|---|---|
| **Discover** | Is this a problem worth solving, and for whom? | Send researchers to talk to users. Interviews return quotes, and you pick out the real problems from the noise | Interviews, observing users, competitor and patent checks | "Polite interest mistaken for demand" (sales far below forecast); a patent conflict |
| **Define** | What exactly must it do, at what cost? | Set the requirements: target price → target unit cost (COGS), year-one volume, must-haves, standards | Costed requirements, standards checked | Missing standard (certification fail later); target cost never checked (margin crushed) |
| **Concept** | Which direction should we develop? | Generate concept cards (each with strengths and trade-offs) and pick one with a **selection matrix** | Genuinely different concepts compared against requirements | Only one idea explored (better rival design appears); no reasons recorded |
| **Prototype** | Does it work, and does it work for people? | Rounds: looks-like → works-like → integrated. Each round reveals issues to fix | Prototype rounds, user tests | Usability problem found by customers; "it worked on the bench" |
| **Verify** | Is it proven, safe and ready to freeze? | Run tests in the lab: drop, temperature, life cycles, user trials, pre-compliance; then **freeze** the design | Test passes on production-intent parts | Field failures, returns, recalls; certification fail |
| **Industrialise** | Can it be made reliably, at the right cost and volume? | Choose a **manufacturing route** and suppliers, DFM review, tooling, first-off samples, pilot run | Samples approved, pilot run yield, cost confirmed | Tooling rework, poor yield, late stock, unit cost over target |
| **Launch** | Can we sell, deliver and support it? | Choose channels, stock level, price, marketing, fulfilment; then watch the sales curve | Pre-orders, channel interest, support ready | Stock-outs or dead stock; a wave of returns; cash runs out |
| **Look after it** | (after launch) | Customer feedback, reviews, returns, cost-down, version 2, end of life | Sales and support data | Reputation slide, a competitor overtakes |

**Overlap, as in real life:** later in the career you can run safe parts of stages in parallel (start supplier talks
during Verify, say), at the cost of a little risk. Simple products can reach launch in under a year of game time;
connected or regulated ones take much longer but sell for more.

## 5. The product

Every product is built from a **brief** (category, users, price point) and gathers **stats** as it goes:

| Stat | Built by | Shows in |
|---|---|---|
| **Desirability** | Discover, Concept, industrial design, branding | Demand and reviews |
| **Function** | Prototype rounds, engineering | Reviews, returns |
| **Usability** | User tests | Reviews |
| **Manufacturability** | DFM, design engineering, route choice | Unit cost, yield, tooling cost |
| **Reliability** | Verify testing | Returns, warranty cost, reputation |
| **Unit cost** | Everything above, route and volume | Margin |
| **Sustainability** | Material choices, repairability, packaging, "do we need to make it at all?" | A growing market segment and awards |
| **Brand** | Name, colour, packaging, photography | Launch reach and price tolerance |

Plus the **hidden risk cards** from shortcuts. Each has a stage where it tends to surface and a cost that grows the
later it does: a cheap fix in Prototype, a tooling change in Industrialise, a recall after launch. Good testers and
thorough stages can **find** hidden risks early (they turn face up while they're still cheap to fix).

**What the product looks like:** each product is drawn from simple parts (body shape, colour, material finish,
buttons or details, logo), so the player sees their design change through the rounds, from a rough grey print to
a finished, branded product in its box. That's done in code with the series art kit, with no hand-made art needed per product.

## 6. Two ways to earn

**Client projects (the consultancy).** Fictional clients bring briefs at different points, like Orion's real
engagement levels: a one-off advice call, a design-for-manufacture review of someone else's design, "take my
prototype to production", ongoing support. Each pays a fee at agreed gates, and your **reputation** grows by sector
(consumer, medical, industrial, outdoor). Clients judge you on how they do afterwards: a client whose product
ships on time and sells comes back and refers others; one whose tooling had to be re-cut does not. This is the
steady income early in a career.

**Your own products (the start-up).** No fee, all the risk, all the upside: you fund development, order stock and
earn the margin on every sale for as long as it sells. This is how a studio gets rich, or goes broke.

Mixing the two is the strategy: client work pays the wages while your own product is in development.

## 7. The studio (what the engine already does)

The studio is a premises you build in, as in the series:

| Room / item | Unlocks |
|---|---|
| Desks and CAD workstations | People to work on projects |
| 3D printers (FDM, then resin) | Faster, cheaper prototype rounds |
| Workshop: CNC, laser cutter, sewing machines | Works-like prototypes in-house, soft goods |
| Electronics bench | Electromechanical and connected products |
| Test lab: drop tower, climate chamber, life-cycle rig | Verify tests in-house (otherwise sent to a test house: slower, dearer) |
| Photo studio | Better launch images (brand) |
| Meeting room | More clients at once, better client happiness |
| Stockroom | Hold your own stock (otherwise a 3PL warehouse charges for it) |

Kit wears and needs repairs (the shared wear system). Morale, wages and hiring are the series' staff system.

**Roles:** design researcher, industrial designer, design engineer, electronics engineer, model maker/prototyper,
test engineer, manufacturing engineer, sourcing and logistics, brand and marketing, customer support. Each has
skills; people get better with experience and training, and some have traits (meticulous, fast, a natural
presenter, great with suppliers).

## 8. Manufacturing and logistics

**Route choice** is the big Industrialise decision, and it's where Orion's advice really shows:

| Route | Tooling cost | Unit cost | Lead time | Minimum order | Good for |
|---|---|---|---|---|---|
| 3D printing | None | High | Days | 1 | Prototypes, tiny runs |
| Bridge / soft tooling | Low | Medium | Weeks | Hundreds | Proving demand before committing |
| Injection moulding | High | Low | Months | Thousands | Volume |
| CNC / sheet metal | Low–medium | Medium | Weeks | Tens | Industrial, metal parts |
| Cut and sew | Low | Medium | Weeks | Hundreds | Soft goods |

**Staged commitment** is a real tactic: launch on a bridge run, then cut the steel tool once sales prove the
volume. Designing out undercuts or using a simpler two-cavity tool (decisions in DFM) cuts tooling cost.

**Suppliers** are a small market of fictional factories near and far: price, quality, reliability, minimum order,
and how well they communicate. Far away is cheaper per part but slower and riskier. First-off samples can come back
wrong.

**Logistics:** sea (cheap, slow) or air (fast, dear) freight, duty, a warehouse, and stock levels. Too little stock
means sell-outs; too much means cash tied up in boxes and storage costs. As Orion says, **cash is usually tightest
at launch**, and the game makes you feel it.

## 9. Launch and after

- **Channels:** crowdfunding (early cash and demand evidence, but a promise to keep), your own web shop (best margin,
  you bring the traffic), retail (volume, low margin, tough terms), distributors abroad.
- **Sales curve:** demand comes from desirability, brand, price, reviews, season and competitors, and fades over
  time unless refreshed.
- **Reviews and returns:** surfaced risk cards turn into bad reviews, warranty claims, returns and, at worst, a recall.
- **Looking after it:** support load, a **cost-down** project (a short loop through Define → Industrialise to
  take cost out), a **version 2** (keeps the brand, starts further along), a **product family** (variants share
  parts and tooling), and **end of life** (take-back or a repairable design wins the sustainability crowd).

## 10. Iteration is the point

Going back is not failure, it's design:

- **Re-do a stage** with different people or a bigger budget when the evidence is poor.
- **Go back a step** when a test fails: back to Prototype from Verify, back to Concept if a new competitor appears.
- **Prototype rounds** are explicitly iterative: each round finds and fixes issues; you decide when it's good enough.
- **Version 2** uses what customers said about version 1.
- The **season review** (from the series) shows how your projects went and where the money went.

## 11. Hands-on moments (the shared timing bar, and a few of its own)

Short, optional, skill-based moments that make a stage feel like work rather than a timer:

- **Sketching** concepts (Concept): quick timing presses generate stronger concept cards.
- **Selection matrix** (Concept): score concepts against requirements; the honest answer gives more evidence.
- **Print and assemble** (Prototype): the shared timing bar for a better round.
- **Drop test** (Verify): call the drop height and watch the result (a fun way to find a hidden risk).
- **Supplier negotiation** (Industrialise): a short haggle on price, minimum order and lead time.
- **Pitch** (client projects and crowdfunding): choose what to show the client or backers.

## 12. Events, goals and scenarios (from the series)

**Morning events:** a supplier's factory closes for a holiday; resin prices rise; a competitor launches something
similar; a rival studio poaches your engineer; a viral video of your product; a certification standard changes;
freight costs spike; a client wants a change late in the day; a design award shortlist.

**Goals (career):** first client paid → first product prototyped → first product launched → first profitable year →
a product family → a studio of ten → a sustainability award → a product still selling after five years.

**Trophies:** first launch, no shortcuts on a whole project, a recall avoided by testing, a product family, a
best-seller, gold at the (fictional) design awards, five-star client reviews, a carbon-light product.

**Scenarios:** "The rescue" (a client's product with a cracked tool and 2,000 units in the warehouse), "From spin-out to
shelf" (a university sensor with no product around it), "Crowdfunded and late" (backers are waiting), "The
cost-down" (same product, 30% cheaper), "Make it last" (a repairable redesign).

**Daily challenge:** the same brief for everyone today: take it from idea to launch in the fewest days with the
best review score.

## 13. Tone and look

- **Voice:** Orion's plain, practical, slightly dry voice: "Make the trade-offs visible." "Evidence before
  commitment." The mentor character (the series has one per game) is an experienced product design engineer who
  asks the uncomfortable question at each gate. Gate screens quote the stage question in Orion's words.
- **Look:** the series' isometric low-poly style and tilt-shift; the studio fills up with prints, prototypes and
  boxes as projects progress; finished products sit on a shelf in the studio, a trophy cabinet you can look at.
- **Honest, not preachy:** the game never stops you rushing; it just lets the consequences arrive on time.

## 14. Tie-in with Orion Design

- A small "Made with Orion Design" link on the title screen and in the end-of-career screen, back to
  `oriondesign.xyz` (as the series links back to the arcade).
- Stage gates use Orion's stage names and questions. The game's in-game glossary can say "read more about this
  stage" and link to the matching section of the idea-to-manufacture page (owner decision, see below).
- **Fictional clients only.** No real client names (Kingspan, Rolltack and so on) appear in the game; real case
  studies inspire fictional briefs (a spin-out's sensor, a travel product that bridges before tooling, a hook
  re-designed to drop its undercuts).

## 15. How it's built (engine reuse)

| Part | From the engine | New for this game |
|---|---|---|
| Studio building, staff, wages, morale | `PremisesGame`, `HudShell`, `PremisesView` | Studio items and roles |
| Days, events, goals, trophies, daily, scenarios, seasons, hands-on, wear | Shared systems | Content |
| Day simulation | | **Project pipeline**: projects, stages, evidence, gates, risk cards |
| Product | | Product model (stats, risks), procedural product view |
| Market | | Demand curve, channels, reviews, returns, competitors |
| Manufacturing | | Routes, suppliers, tooling, stock, freight, warehouse |
| Clients | | Briefs, fees, reputation by sector, referrals |
| HUD tabs | Build, Staff, Money | **Projects** (the pipeline board), **Products** (on sale), **Suppliers**, **Clients** |
| Tests | `SimHarness` and the `[series]` checks | Project and market tests, scripted player, balance bands |

The main difference from the series: those games simulate a busy day of customers; this one simulates weeks of
project work. The day still exists (the clock, the studio with people at desks and printers running), but most of
the interesting change happens between days, at the gates and in the market.

## 16. Building it in steps

| Step | What | Size |
|---|---|---|
| P1 | Project pipeline sim headless: one project, seven stages, evidence, gates, risk cards that surface later; tests | M |
| P2 | Product model and market: stats, unit cost, demand, sales curve, reviews, returns; a scripted player | M |
| P3 | Studio in Unity on the engine: build, staff, the Projects board, gate screens, the mentor | L |
| P4 | Manufacturing and logistics: routes, suppliers, tooling, stock, freight | M |
| P5 | Client projects and reputation | M |
| P6 | Procedural product view (grey print to boxed product) and the product shelf | M |
| P7 | Hands-on moments, events, goals, trophies, scenarios, daily | M |
| P8 | Balance (careers of years), phone and tablet QA, thumbnail, list in the arcade as early access | M |

An early-access version is playable after **P3** (own products only, simplified manufacturing), in keeping with the
arcade's "list it as soon as it's remotely playable" rule.

## 17. Decisions for the owner

1. **Name.** Working title *Let's Make A Product!* keeps the series family feel. Alternatives: *Idea to Shelf*,
   *Prototype*, *The Product Studio*. Should it sit in the Let's Open A… series in the arcade, or stand apart?
2. **Client work in the first version,** or own products only to start?
3. **How strongly to tie it to Orion Design:** a single link, stage-by-stage "read more" links to the website, or
   a version for workshops and teaching (for example, for students or first-time founders).
4. **Scope of product types at launch:** plastic consumer products only, or electronics and soft goods from the start.
5. **The mentor:** a fictional character, or a nod to Orion's own voice.
