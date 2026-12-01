// Things to say to the subject: prompts that photographers use to get natural expressions.
export const PROMPTS = {
  portrait: [
    'Fake the biggest laugh you can… now a real one.',
    'Think of the best meal you’ve ever had.',
    'Look away, take a breath, and look back at me slowly.',
    'Tell me about your favourite holiday.',
    'Close your eyes, relax your face, and open them on three.',
    'Give me your “I just got great news” face.',
    'Push your chin forward a little, like a turtle. Now relax.',
    'Shake out your shoulders and hands. Now settle.',
    'Smile with just your eyes.',
    'What’s the last thing that made you laugh?',
  ],
  group: [
    'Everyone look at the person on your left and laugh.',
    'On three, everyone shout your favourite food!',
    'Squeeze in like you really like each other.',
    'Everyone close your eyes… open on three.',
    'Look at whoever is the worst dancer.',
    'Group hug, then turn back to me!',
    'Everyone point at the person most likely to be late.',
  ],
  selfie: [
    'Think of someone who makes you laugh.',
    'Close your eyes, breathe out, open them as you smile.',
    'Try a three-quarter turn: one ear a little closer to the lens.',
    'Laugh like you just heard the best joke.',
    'Slightly push your face towards the lens, then tilt your chin down a touch.',
  ],
  outfit: [
    'Walk towards me slowly, and keep walking.',
    'Look down at your shoes, then up at me.',
    'Adjust your sleeve or jacket like no one is watching.',
    'Step to the side and glance back over your shoulder.',
    'Lean on something: a wall, a railing, a doorway.',
  ],
  pet: [
    'Make a squeaky noise just above the lens.',
    'Hold a treat right next to the camera.',
    'Say their name, then wait for the head tilt.',
    'Crinkle a wrapper or toy to catch their attention.',
  ],
};
PROMPTS.groupSelfie = PROMPTS.group;

// Prompts that tend to get a laugh, and ones that get a stiff subject moving.
const LAUGH = /laugh|funny|joke|worst dancer|favourite food|most likely|great news/i;
const LOOSEN = /shake|walk|breathe|close your eyes|adjust|lean|look away|look down|turn/i;

/** A prompt for the scene, different from the previous one. need: 'laugh' or 'loosen' prefers matching prompts. */
export function nextPrompt(scene, previous = null, random = Math.random, need = null) {
  const all = PROMPTS[scene] || PROMPTS.portrait;
  const wanted = need === 'laugh' ? all.filter((prompt) => LAUGH.test(prompt)) : need === 'loosen' ? all.filter((prompt) => LOOSEN.test(prompt)) : [];
  const list = wanted.filter((prompt) => prompt !== previous).length ? wanted : all;
  if (list.length === 1) return list[0];
  let prompt;
  do { prompt = list[Math.floor(random() * list.length)]; } while (prompt === previous);
  return prompt;
}
