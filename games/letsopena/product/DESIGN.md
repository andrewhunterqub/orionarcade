# Let's Make A Product!: design document

*A product development studio sim: take physical products from a hunch to the shelf and beyond. Built on the
Let's Open A… engine. Owner's decisions of 10 December 2026 are folded in (section 17).*

---

## 1. The pitch

You start as a lone product designer with a laptop in a spare room, taking on client work: an advice call
here, a design-for-manufacture review there, then whole products from idea to launch. Prototypes and tests are
bought in at first. Every fee is a choice: save it, or invest it in your own printers, workshop and test lab, and
eventually in products of your own, paid for with your own money. Take each product through research, concepts,
prototypes, testing, tooling, manufacture, shipping and launch, then keep it alive: fix what customers complain
about, take cost out, bring out the version 2, build a product family. Grow the spare room into a studio with a
workshop, a test lab and a team, with Andrew from Orion Design as your mentor at every gate.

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

## 5a. Products and markets

The game covers a wide range of physical products, each with its own development needs, risks and buyers. Product
types unlock as the studio's capability grows (you can't take on a connected device without an electronics bench
and an engineer who knows the radio rules).

| Family | Examples | What makes it different |
|---|---|---|
| **Simple consumer products** | Phone stand, wall hook, kitchen tool, bike accessory | Quick, cheap to tool, crowded market: design and brand decide |
| **Soft goods** | Bags, travel accessories, pet beds, wearable straps | Cut-and-sew suppliers, fabric choice, sizing |
| **Home and furniture** | Lamp, shelving, planter, small furniture | Bulky to ship, finish quality, flat-pack design |
| **Outdoor and sport** | Camping kit, fitness gear, water bottles | Durability and weather tests, seasonal sales |
| **Children's products** | Toys, nursery items | Strict safety standards, parents read every review |
| **Electromechanical** | Kitchen appliance, power tool accessory, motorised device | Electronics bench, electrical safety certification |
| **Connected devices** | Smart sensor, tracker, home gadget | Firmware, radio certification, app support costs after launch |
| **Medical and health** | Mobility aid, monitoring device | Regulatory approval, long Verify, high price, slow but steady sales |
| **Industrial and scientific** | Benchtop instrument, test fixture, sensor enclosure | Small volumes, CNC and sheet metal, specialist buyers who pay for precision |

**Target markets.** Every brief names who it's for, and each **market segment** has its own wants, price
sensitivity, size and way of finding products:

| Segment | Cares about | Price sensitivity | Finds products through |
|---|---|---|---|
| Students | Price, looks | High | Social media, word of mouth |
| Young professionals | Design, convenience | Medium | Social media, online shops |
| Families with young children | Safety, durability, value | High | Reviews, retail |
| Older adults | Ease of use, reliability | Medium | Retail, recommendations |
| Enthusiasts and hobbyists | Performance, detail | Low | Forums, specialist shops, crowdfunding |
| Outdoor and sport | Toughness, weight | Medium | Specialist shops, reviews |
| Eco-conscious buyers | Repairability, materials, packaging | Low | Word of mouth, ethical shops |
| Professionals and trade | Reliability, time saved | Low | Distributors, trade shows |
| Healthcare buyers | Compliance, evidence | Low (but slow) | Procurement, clinical trials |
| Businesses (B2B) | Cost, lead time, support | Medium | Direct sales, tenders |

Discover is where you learn what a segment really wants (and whether it exists). Define fixes the price point for
it. The wrong segment, or a product designed for "everyone", is one of the commonest hidden risks.
## 6. Two ways to earn

You start as a **one-person consultancy doing client work**, with no money to make products of your own. Client
fees build up cash and reputation; you then **invest** them, step by step, in your own kit and, eventually, your
own products. The career is a ladder of investment decisions.

**Client projects (the consultancy).** Fictional clients bring briefs at different points, matching Orion's real
engagement levels:

| Engagement | What the client wants | Stages you work on | Pays |
|---|---|---|---|
| Advice call / product review | A second view on an idea, prototype or cost assumption | One gate review | Small, quick |
| Concept and prototype support | Concepts, CAD, prototypes, test priorities | Concept → Prototype | Medium |
| Design-for-manufacture review | Someone else's design made makeable and cheaper | Industrialise (DFM only) | Medium |
| Manufacturing route strategy | Prototype, bridge or production route, supplier readiness | Industrialise | Medium |
| Full development | "Take my idea to production" | Discover → Launch | Large, staged fees |
| Ongoing support | Cost-down, version 2, product family for an existing product | Look after it | Retainer |

Each pays at agreed gates, and your **reputation** grows by sector (consumer, outdoor, medical, industrial,
children's, home). Clients judge you on how they do afterwards. A client whose product ships on time and sells
comes back and refers others. One whose tooling had to be re-cut does not. Early on you can only take the small
engagements; bigger briefs open as reputation and capability grow. Clients don't pay for shortcuts: you choose how
thorough to be, and they live with the result.

**The investment ladder.** Early on, everything physical is bought in from outside: a print bureau for
prototypes, a test house for Verify, contract manufacturers. It's slow, dear and out of your control. Fees fund
your own capability, and each step makes projects faster, cheaper and more thorough:

| Step | Invest in | Effect |
|---|---|---|
| 1 | A better computer and CAD licence | Faster concept and engineering work |
| 2 | A desktop FDM printer | Prototype rounds in days, not weeks |
| 3 | Resin printer, then a workshop (CNC, laser, sewing) | Looks-like and works-like prototypes in-house; soft goods |
| 4 | Electronics bench | Electromechanical and connected products |
| 5 | Test lab (drop tower, climate chamber, life-cycle rig) | Verify in-house: cheaper, and finds hidden risks sooner |
| 6 | Photo studio, stockroom | Better launches; hold your own stock |
| 7 | Bigger premises | Room for more teams and more projects at once |

**Your own products (the start-up).** Once there's cash to spare, put your own money into a product of your own: you
fund development, order stock and earn the margin on every sale for as long as it sells. All the risk, all the
upside. Later, more ways to fund them open up: pre-orders and crowdfunding (cash and demand evidence early, but a
promise to keep), a bank loan (interest, and the bank wants a plan), or an investor (cash for a share of the profit).

**Mixing the two is the strategy:** client work pays the wages while your own product is in development, and what
you learn on one feeds the other (a supplier you found for a client, a test rig you bought for your own product).
## 7. The studio (what the engine already does)

The studio is a premises you build in, as in the series. It starts as a spare room with one desk; the
investment ladder (section 6) fills it up:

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
- **Looking after it:** support load, **upgrade projects** (section 9a), a **product family** (variants share
  parts and tooling), and **end of life** (take-back or a repairable design wins the sustainability crowd).

## 9a. Upgrade projects

A product on sale is never finished. **Upgrade projects** improve an existing product, yours or a client's, and
they're a big part of the game: shorter and cheaper than a new product, but with their own traps. Each one starts
partway along the pipeline, carrying over the evidence the product already has, and loops back through only the
stages the change touches.

| Upgrade | Why you'd do it | Stages it goes back through | What it changes | Its own risks |
|---|---|---|---|---|
| **Cost-down** | Margin squeezed, a retailer wants a lower price | Define → Concept (light) → Verify → Industrialise | Unit cost ↓ | Quality drops with the cost; customers notice |
| **Sustainability redesign** | Eco-conscious buyers, regulations, awards | Define → Concept → Prototype → Verify → Industrialise | Sustainability ↑ (recycled or bio-based material, fewer parts, less packaging, repairable) | New material behaves differently; may cost more |
| **New features** | Reviews ask for it, a competitor has it | Discover (light) → Define → Concept → Prototype → Verify → Industrialise | Desirability and function ↑, price can rise | Feature creep, new failure modes, re-certification |
| **Change supplier** | Price, quality, a supplier closes, a shorter lead time | Industrialise (and Verify on first parts) | Cost, quality, lead time, reliability of supply | First-off parts differ from the old supplier's; transfer of tooling |
| **Change material** | Cost, feel, strength, sustainability, a shortage | Concept (light) → Prototype → Verify → Industrialise | Cost, function, sustainability | Shrinkage and fit change, new tests needed, colour match |
| **Change process** | Volume has grown (3D print → bridge tool → injection mould; fabrication → casting), or shrunk | Industrialise, with design changes for the new process (DFM) | Unit cost, tooling cost, lead time | Design must change to suit the process; new tooling risk |
| **Reliability fix** | Returns, warranty claims, a surfaced risk card | Prototype → Verify → Industrialise | Reliability ↑, returns ↓ | Fix one thing, break another; a recall if it's too late |
| **Compliance update** | A standard changes, entering a new country | Define → Verify | Can keep selling, or sell in a new market | Certification fees, a forced redesign if it fails |
| **Range extension** | New colours, sizes, a pro or junior version | Concept → Prototype (light) → Industrialise | A new variant sharing parts and tooling | Too many variants: stock spread thin |
| **Packaging and brand refresh** | Tired look, a new channel (retail needs shelf-ready packs) | Concept → Industrialise (packaging only) | Brand ↑, shipping cost | Retailer rejects the pack; old packs left over |

**Running change or new version.** Each upgrade goes on sale one of two ways:

- **Running change:** the improved product quietly replaces the old one. It's quick and cheap. Old stock still has to
  sell first (or be written off), and spare parts must still fit products already sold.
- **New version (v2):** a launch of its own, with new marketing and a higher price. Version 1 customers may wait for
  it (sales dip before launch), and you decide whether to keep version 1 on sale as the cheaper option.

**Change control.** Any change to a frozen design reopens Verify for the parts it touches. Skipping that
re-verification is the classic upgrade shortcut, and it leaves the same hidden risk cards as a new product: the
cheaper plastic that cracks in winter, the new supplier whose parts don't quite fit.

**Where upgrades come from:**

- **Your own products:** prompted by sales and review data (the Products tab shows what customers complain about and
  where the margin goes), rising material or freight costs, a competitor, a supplier closing, a regulation change, or a
  morning event.
- **Client work:** the ongoing-support retainer (section 6) is mostly upgrade work. Clients from earlier projects come
  back with "make it cheaper", "make it greener" or "our supplier has gone bust", and repeat clients are worth more
  reputation.
- **Andrew's debrief** after a launch suggests the upgrade the evidence points to.

Upgrades keep a product earning for years: a well-looked-after product with a couple of cost-downs and a
sustainability redesign can outsell a string of new launches. One of the trophies is for a product still selling
after five years.

## 10. Iteration is the point

Going back is not failure, it's design:

- **Re-do a stage** with different people or a bigger budget when the evidence is poor.
- **Go back a step** when a test fails: back to Prototype from Verify, back to Concept if a new competitor appears.
- **Prototype rounds** are explicitly iterative: each round finds and fixes issues; you decide when it's good enough.
- **Upgrade projects** (section 9a) improve a product already on sale: cheaper, greener, new features, a different
  supplier, material or process. Version 2 uses what customers said about version 1.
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
  commitment." Gate screens quote the stage question in Orion's words.
- **The mentor is Andrew (Orion Design's founder, playing himself).** He introduces the game, sits in on every gate
  and asks the uncomfortable question ("Who did you hear that from?", "What does it cost to make, really?"),
  reacts when a hidden risk surfaces, and gives the end-of-project debrief. His lines are written in his own
  plain, first-person voice and kept short. He's drawn in the series' low-poly character style. Every line of his is
  for Andrew to approve before release, as it speaks for him and his business.
- **Look:** the series' isometric low-poly style and tilt-shift; the studio fills up with prints, prototypes and
  boxes as projects progress; finished products sit on a shelf in the studio, a trophy cabinet you can look at.
- **Honest, not preachy:** the game never stops you rushing; it just lets the consequences arrive on time.

## 14. Tie-in with Orion Design

The game is a showcase for Orion Design, so the link back is part of the design, not an afterthought:

- **Stage gates link to the real process.** Each gate screen has a "Read more: Orion's guide to this stage" link
  to the matching part of `oriondesign.xyz/idea-to-manufacture/` (Discover, Define, Concept, Prototype, Verify,
  Industrialise, Launch). The anchors are checked against the live page when it's built.
- **Andrew's debriefs** end with a relevant link: the free tools, the guides or the roadmap on `oriondesign.xyz`.
- **The title screen and end-of-career screen** carry "Made with Orion Design" and a link to the website, and an
  "Got a real product idea? Talk to Orion" link to the contact page.
- **Fictional clients only.** No real client names (Kingspan, Rolltack and so on) appear in the game. Real case
  studies inspire fictional briefs: a spin-out's sensor with no product around it, a travel product that launches
  on a bridge run before committing to tooling, a hook redesigned to lose its undercuts.
- **Links open in a new tab** and never interrupt play; they live on the gate, debrief and title screens.
- **The arcade listing** describes it as a game by Orion Design about developing real products.

**Accounts and the Orion mailing list.** Sign-in works as in the other arcade games (Google, Facebook, Microsoft,
GitHub or an emailed link; optional; saves follow you between devices). Joining Orion Design's mailing list is
offered alongside it, but as its own choice:

- The sign-in box has an **unticked** checkbox: "Send me occasional emails from Orion Design about product design
  (unsubscribe any time)". Signing in without ticking it never adds anyone to the list.
- When ticked, the game records the consent (account, email, date and time, the exact wording shown, where it was
  given) and passes the email to Orion's mailing list. Every email has an unsubscribe link, and unsubscribing or
  deleting the account removes them.
- The same offer can be made at natural moments later (after the first launch, in Andrew's debrief, on the
  end-of-career screen), again unticked and optional, and only to players who haven't already said yes or no.
- **Wording.** A warm invitation, with the choice left to the player:

  *In the sign-in box, under the sign-in buttons:*

  > **Join the Orion Design mailing list**
  > Occasional emails from Andrew on taking real products from idea to manufacture, and new free tools.
  > No spam, and you can unsubscribe any time.
  >
  > ☐ Yes, please add me to the mailing list

  *After the player's first launch, in Andrew's debrief:*

  > "Nice work getting that one out of the door. If you'd like more of this, the real version, I send the occasional
  > email about product design: what goes wrong, what it costs, and how to avoid the expensive surprises. Please join
  > the mailing list if that sounds useful."
  >
  > [ Join the mailing list ]   [ Not now ]

  *On the end-of-career screen:*

  > **Thanks for playing.** Please join the Orion Design mailing list for product design tips and new tools, or
  > talk to Orion if you have a real product idea.
  >
  > [ Join the mailing list ]   [ Talk to Orion ]   [ No thanks ]

  The two buttons look equally important (the "no" isn't hidden or greyed out), the box is never ticked for the
  player, and a "Join" button asks for the email (or uses the signed-in one, shown so they can see it) before
  confirming. The lines in Andrew's voice are for him to approve, like the rest of the mentor's script.
- The arcade's privacy page is updated first: it currently promises that sign-in details are used only for signing
  in, so it needs to say what the mailing list is, who runs it and how to leave. Players who signed in before the
  change are not added; they can opt in with the checkbox.
- Why not make joining the list part of signing in: under UK GDPR and the email marketing rules (PECR), consent to
  marketing has to be a separate, freely given opt-in, not a condition of using the game, and the "existing
  customer" exception doesn't cover a free game sign-in. Some players may also be children. (Worth a quick check
  with someone who advises on data protection before launch.)
- Building it: an arcade-wide change in `site/assets/account.js` (the checkbox and a consent record), a
  `consents` collection with Firestore rules (the owner publishes `firestore.rules`), and the mailing list itself in
  **listmonk** (below).

**The mailing list: listmonk.** Orion's list runs on [listmonk](https://listmonk.app), a free, open-source
(AGPL), self-hosted mailing list manager, so the subscriber list stays under Orion's control.

| Part | Choice |
|---|---|
| Where it runs | A small server (a low-cost VPS, or a container host such as Fly.io or Railway), with its PostgreSQL database, on a subdomain such as `lists.oriondesign.xyz` |
| Sending | An email-sending service behind it (Amazon SES is the cheapest at this scale; Brevo or Postmark are alternatives), with the domain's SPF, DKIM and DMARC records set up so emails arrive |
| The list | One public list, "Orion Design", set to **double opt-in**: subscribers get a confirmation email and are only added once they click it |
| Privacy settings | Per-subscriber open and click tracking off; subscribers can export and wipe their own data; unsubscribe link in every email |
| From the game | When the box is ticked (or "Join the mailing list" is pressed), the arcade sends the email to listmonk's public subscription endpoint for that list (public, so no secret key in the site's code). listmonk sends the confirmation email. listmonk's settings must allow requests from the arcade's address |
| Consent record | Kept twice: in Firestore (account, date and time, the exact wording, where it was given) and in listmonk (the confirmed opt-in and its date) |
| Leaving | Unsubscribing in an email, deleting the arcade account, or asking Orion removes them from the list; the Firestore record notes the withdrawal |
| Abuse | Double opt-in means nobody can be added without confirming from their own inbox; the arcade also limits how often the form can be sent |

Setting up the server, the sending service and the DNS records is a one-off job for the owner (or done together);
the game and arcade code only need the list's public address.

**Collecting now, sending later (from December 2026).** Orion isn't sending emails yet, so opt-ins are gathered
across the whole arcade now and listmonk comes later:

- The sign-in box carries the opt-in (unticked, wording as above plus "We're not sending emails yet; we'll ask you
  to confirm before the first one"). Ticking it records `mailingList/{uid}` in Firestore: the sign-in email
  (already verified by Google or the emailed link), joined or not, the exact wording, where (which game or page) and
  when. The account menu shows the choice and lets the player join or leave at any time; deleting the account
  deletes the record.
- It's built and live in the code but **switched off** (`mailingList = false` in `site/assets/firebase-config.js`)
  until the owner publishes the updated `firestore.rules`; then it's switched on.
- **When emails start:** export the opted-in records, import them into listmonk as *unconfirmed*, and send one
  double opt-in confirmation email. Only those who confirm stay on the list. That gives double opt-in and refreshes
  consent that may be months old. Update the privacy page to name listmonk and the sending service before the import.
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
| P1 | Project pipeline sim headless: client briefs, seven stages, evidence, gates, risk cards that surface later; tests | M |
| P2 | Product model, product families and market segments: stats, unit cost, demand, sales curve, reviews, returns; a scripted player | M |
| P3 | Studio in Unity on the engine: build, staff, the Projects board, gate screens, Andrew as mentor, Orion links | L |
| P4 | Investment ladder (bought-in services → own machines and lab) and own products with self-funding | M |
| P4a | Upgrade projects: starting partway along the pipeline, change control, running change or new version, old stock | M |
| P5 | Manufacturing and logistics: routes, suppliers, tooling, stock, freight | M |
| P6 | Procedural product view (grey print to boxed product) for each product family, and the product shelf | M |
| P7 | Funding (pre-orders, crowdfunding, loans, investors), hands-on moments, events, goals, trophies, scenarios, daily | M |
| P8 | Balance (careers of years), phone and tablet QA, thumbnail, list in the arcade as early access | M |

An early-access version is playable after **P3**: client work through the full pipeline with bought-in prototyping,
a handful of product families, and Andrew at the gates. Own products follow with P4.
## 17. Owner decisions (10 December 2026)

1. **Name: *Let's Make A Product!*** It joins the Let's Open A… family in the arcade (tagged `lets-open-a`) and gets
   its own folder, `games/letsopena/product` (alongside the series games, sharing the engine; arcade slug `product`).
2. **Client work first, own products through investment.** The career starts with consultancy work; fees fund the
   investment ladder (own prototyping machinery, workshop, test lab, premises) and, in time, the studio's own
   products, paid for with its own money (section 6).
3. **Tie in with the Orion Design website:** stage gates, debriefs and the title screen link to `oriondesign.xyz`
   (section 14).
4. **A wide range of product types and target markets:** nine product families and ten market segments (section 5a).
5. **Andrew is the mentor,** playing himself in Orion's voice; his lines are his to approve (section 13).
6. **Upgrade projects** on products already on sale, for clients and for the studio's own products: cost-down,
   sustainability, new features, supplier, material or process changes and more (section 9a).
7. **Sign-in like the other arcade games, with Orion's mailing list offered at sign-in.** Written as a separate,
   unticked opt-in (section 14), because a list that comes automatically with signing in isn't allowed under UK
   data protection and email marketing rules. Needs the privacy page updated and the Firestore rules published.
8. **The mailing list runs on listmonk**, self-hosted, with double opt-in (section 14).

Still open: Andrew's sign-off on the mentor's lines; confirming the opt-in approach to the mailing list (and a quick
data-protection check); setting up the listmonk server and its sending service; and whether to make a classroom
or workshop version later.

## 18. Progress

**Step P1 done (10 December 2026): the project pipeline, headless.** `Assets/Scripts/Sim`: `MakeContent` (the pack,
seven roles, studio items, Orion's seven stages with their questions and "ready to move on when" tests, nine product
families, ten market segments, fourteen hidden risks, five client engagement types), `MakeState` (projects, risk
cards, briefs, callbacks, the day's books) and `MakeGame` (a `PremisesGame`: client briefs each week, accepting jobs,
putting people on them, daily work by role fit and skill, evidence, gates, moving on early leaving hidden risks,
risks found early by good work and testing, risks surfacing later with costs that double per stage, staged fees,
hand-over with the client's review and reputation, problems coming back from clients after hand-over, the spare room
holding three people, the shared timing bar as "a focused hour"). Everything else comes from the engine.

On a client's job, a surfaced risk costs the studio extra days, quality and (for its own shortcuts) reputation; the
client pays for re-cut tools and re-tests. Cash costs arrive with the studio's own products (P4).

Tests: 21 passing (10 for this game, the 11 shared `[series]` checks), run in CI. Scripted studio over 24 weeks:
profitable, reputation 20 by about day 80 (full development unlocks), 8 of 11 goals; client ratings around 3 stars
(to tune with P2). No build workflow or arcade listing yet: those come with the playable version (P3).

**Step P3 done (10 December 2026): the playable studio, early access.** `Assets/Scripts/Game`: `MakeRunner`,
`MakeView` (staff at their desks, working on laptops) and `MakeHud` on the engine's `HudShell`: the Projects board
(stage, evidence and quality bars, problems found and surfaced, who's on it), client briefs, gate screens with
Andrew's question, the "ready to move on when" test, his line on rushing and a link to Orion's guide to that stage,
plus the shared Build, Staff and Money tabs, title (with "Made with Orion Design" and "Got a real product idea? Talk
to Orion"), report, events, trophies, daily challenge and scenarios. Listed in the arcade as early access via
`.github/workflows/product-build.yml`, and in the series row of every game.

Andrew's lines in `MakeHud` (`Andrew()`, `ShowIntro`) are drafts awaiting his approval (section 13).

**Step P2 done (10 December 2026): products and markets.** Every product now has seven stats (desirability, function,
usability, manufacturability, reliability, sustainability, brand). Each stage builds its own (`StageDef.Builds`), in
proportion to the evidence gathered and how well the team suits the stage, so rushing a gate leaves the product
weaker as well as leaving hidden risks. Each market segment weighs the stats differently (`SegmentDef.Wants`), which
gives a product its **appeal** to the segment it's for; briefs say what each segment cares about.

After hand-over a client's product goes **on sale for twelve weeks** (`Sale`): weekly sales from the segment's size,
the family's demand and appeal (a typical product, appeal 48, sells exactly the client's forecast), a launch curve
that fades, and **returns** from anything still hidden in it (each risk drags down the stat it hurts; "polite
interest, not demand" cuts sales hard). Buyers' reviews come in each Friday with the figures and show in the day's
report. At twelve weeks: **a hit** (40% over forecast) adds reputation in proportion to how much of the product was
the studio's work; **a flop** (under 60%) costs a little the same way. New goal and trophy: a hit, and three hits.

Tests: 26 passing (5 new). `dotnet run -- market` reports how clients' products do across scripted careers: with
every stage finished properly, about 40% hits, 45% steady, 15% flops (mostly inherited "polite interest" from the
client's own research). Unit cost and margin matter from P4, when the products are the studio's own.

**Step P4 done (10 December 2026): the investment ladder and your own products.**

*Kit* (Build, Kit; each with its own model): render workstation (Define, Concept and Industrialise quicker), desktop
3D printer (Prototype quicker, bureau bills halved), resin printer (better prototypes), workshop bench (CNC, laser,
sewing: no bureau bills with a printer, soft goods), electronics bench (electromechanical and connected products),
test lab (Verify in-house, finds hidden problems 60% more), photo corner (Launch quicker, stronger brand). Clients
only bring soft goods, electromechanical, connected and medical work once the studio has the kit for it. Desks
moved to their own Build tab, "Desks". Engine: `ItemDef.Cat` lets a game list items under a tab of its own.

*Your own products* (Briefs tab, from reputation 10 and £5,000 in the bank): pick a product family and who it's for;
all seven stages, no fee and no deadline. Problems that surface cost you money (`CostOf`). Launching pays for the
family's tooling and a first order of about six weeks' stock (unit cost falls as manufacturability rises). It sells
for as long as people buy it, limited by stock: reordering is automatic (can be switched off; a sell-out loses
sales), you keep 60% of the shop price, returns are refunded, and anything left hidden comes back after launch as
refunds, repairs or a recall, costing money and reputation. New goals (launch a product; £10,000 profit from your
own) and a trophy (your own hit).

Tests: 33 passing. Scripted careers over a year launch one product of their own and it's a hit; studios that do end
the year around £75,000 against £25,000 without. Probably too generous: one for the balance pass (P8), along with
client ratings (still about 2.5 to 3 stars).

**Step P4a done (10 December 2026): upgrade projects.** Six upgrades (`MakeContent.Upgrades`), each going back through
only the stages it changes, with lighter stages (the evidence carries over) and its own targets added to what each
stage builds: cost-down (Verify to Industrialise: manufacturability, so unit cost), sustainability redesign (Define to
Industrialise), new features (Discover to Industrialise: desirability and function), change supplier (Industrialise),
reliability fix (Prototype to Industrialise), packaging and brand refresh (Launch). An upgrade starts from the product
as it is; rushing its gates (skipping the re-testing) leaves new hidden risks, as on a new product.

*For clients:* from reputation 8, a past client sometimes comes back with an upgrade to a product you worked on (it
replaces one of the week's briefs); delivering it adds a point of reputation for the repeat business. *On your own
products:* "Improve it" on a product on sale, paying a share of the family's tooling to put it in as a **running
change** (new stock at the new unit cost, appeal and returns reassessed, and a lift in sales as the product is
refreshed). New versions (v2 alongside v1) are left for later. New goal: put an upgrade into one of your own products.

Tests: 36 passing (3 new).

**Orion theme (12 December 2026).** `Resources/UI/Make.uss` re-skins every Series panel, button, tab, chip, bar and toast
in Orion's palette (space blue panels, teal for good and primary, magenta for bad, amber for warnings); the shopfront and
the founder use it too. No Series browns remain.

**Hands-on mini-games (13 December 2026).** Fourteen short tap-only games, two for each stage, that evoke the real
activity (`MakeContent.MiniGames`, UI in `Game/MakeMiniGames.cs`):

| Stage | Game | What you do |
|---|---|---|
| Discover | Customer interviews | Ask the open questions, skip the leading ones, against the clock |
| Discover | Affinity mapping | Sort nine user quotes into need, pain and nice to have |
| Define | Target cost | Choose a body, fixings, finish and pack to hit a unit cost with the best quality |
| Define | Write the spec | Pick out the requirements you could actually test |
| Concept | Sketch sprint | Catch ideas as they pop up; the genuinely different ones are worth three |
| Concept | Concept selection | Three rounds: pick the concept that best fits a market's priorities |
| Prototype | 3D print | Stack the layers; overhang is trimmed off |
| Prototype | Fit check | Press the part in when the clearance is right: not cracked, not rattling |
| Verify | Read the test data | Tap the results over the limit, and only those |
| Verify | Climate chamber | Heat and cool to hold the chamber in band |
| Industrialise | First-off inspection | Reject cracked, short-shot and off-colour parts on the conveyor |
| Industrialise | Line balancing | Move tasks between stations so none holds up the line |
| Launch | Photo shoot | Shoot when the product's centred in the frame |
| Launch | Plan the shipment | Sea, rail or air for four orders: on time and on budget |

A project card offers "Hands-on: {game}" once a day in the morning; the stage's two games take turns by day. The score
(0 to 1) gives up to an eighth of the stage's evidence, lifts the stats the activity builds, nudges quality, and the
checking games can find a matching hidden risk early. Harder product families run the games faster. Goal: try five
different activities; trophy: all fourteen. Andrew's line on each game's intro is a draft for him to approve.
