const $ = id => document.getElementById(id);
const video = $('video');
const preview = $('preview');
const demo = $('demo');
const settings = $('settings');

function openDatabase() {
  return new Promise((resolve, reject) => {
    const request = indexedDB.open('woopbooth', 1);
    request.onupgradeneeded = () => {
      request.result.createObjectStore('settings');
      request.result.createObjectStore('sessions', { keyPath: 'id' });
    };
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
  });
}

const database = openDatabase();

async function query(store, mode, action) {
  const db = await database;
  return new Promise((resolve, reject) => {
    const tx = db.transaction(store, mode);
    const request = action(tx.objectStore(store));
    tx.oncomplete = () => resolve(request.result);
    tx.onabort = () => reject(tx.error || new Error('Enregistrement interrompu.'));
  });
}

function report(error) {
  $('message').textContent = error ? error.message : '';
}

function show(screen) {
  for (const id of ['setup', 'event', 'result']) $(id).hidden = id !== screen;
  $('leave').hidden = screen === 'setup';
}

function canvas(width, height) {
  const target = document.createElement('canvas');
  target.width = width;
  target.height = height;
  return target;
}

function cover(context, image, x, y, width, height) {
  const sourceWidth = image.videoWidth || image.width;
  const sourceHeight = image.videoHeight || image.height;
  const scale = Math.max(width / sourceWidth, height / sourceHeight);
  const cropWidth = width / scale;
  const cropHeight = height / scale;
  context.drawImage(image, (sourceWidth - cropWidth) / 2, (sourceHeight - cropHeight) / 2,
    cropWidth, cropHeight, x, y, width, height);
}

function sample(target, pose) {
  const ctx = target.getContext('2d');
  const { width, height } = target;
  const gradient = ctx.createLinearGradient(0, 0, width, height);
  gradient.addColorStop(0, ['#385d55', '#465b82', '#614d73'][pose % 3]);
  gradient.addColorStop(1, '#161b23');
  ctx.fillStyle = gradient;
  ctx.fillRect(0, 0, width, height);
  ctx.strokeStyle = '#d2f582';
  ctx.lineWidth = 3;
  ctx.strokeRect(width * .32, height * .18, width * .36, height * .64);
  ctx.fillStyle = '#f5f5e9';
  ctx.font = 'bold ' + Math.round(height / 16) + 'px system-ui';
  ctx.textAlign = 'center';
  ctx.fillText('Simulation · pose ' + (pose + 1), width / 2, height * .53);
}

let png = null;
let overlay = null;
let stream = null;
let current = null;
let active = false;
let urls = [];
let editingId = null;
let knownEvents = new Map();
const defaultEvent = {
  name: 'Mon événement', source: 'demo', poses: 2,
  firstDelay: 3, nextDelay: 3, reviewDelay: 0, png: null,
};

function compose(target, frames, count) {
  const ctx = target.getContext('2d');
  ctx.fillStyle = '#f0f2e7';
  ctx.fillRect(0, 0, 1800, 1200);
  const zones = {
    1: [[54, 54, 1692, 1092]],
    2: [[54, 54, 828, 1092], [918, 54, 828, 1092]],
    3: [[54, 54, 1100, 1092], [1190, 54, 556, 528], [1190, 618, 556, 528]],
  };
  zones[count].forEach((zone, i) => cover(ctx, frames[i], ...zone));
  if (overlay) ctx.drawImage(overlay, 0, 0, 1800, 1200);
}

function updatePreview() {
  const count = Number($('poses').value);
  const frames = Array.from({ length: count }, (_, i) => {
    const frame = canvas(600, 400);
    sample(frame, i);
    return frame;
  });
  compose(preview, frames, count);
}

function setOverlay(file, image) {
  overlay?.close();
  png = file;
  overlay = image;
  $('clear').hidden = !image;
  updatePreview();
}

$('template').addEventListener('change', async () => {
  const file = $('template').files[0];
  if (!file) return;
  try {
    if (file.type !== 'image/png') throw new Error('Choisis un fichier PNG.');
    setOverlay(file, await createImageBitmap(file));
    report();
  } catch (error) {
    $('template').value = '';
    report(error);
  }
});
$('clear').onclick = () => {
  $('template').value = '';
  setOverlay(null, null);
};
$('poses').onchange = updatePreview;

function stopCamera() {
  stream?.getTracks().forEach(track => track.stop());
  stream = null;
  video.srcObject = null;
}

function updateEventPicker() {
  const options = [new Option('Nouvel événement', '')];
  for (const event of knownEvents.values()) options.push(new Option(event.name, event.id));
  $('events').replaceChildren(...options);
  $('events').value = editingId || '';
}

async function loadEvent(event = defaultEvent) {
  const image = event.png ? await createImageBitmap(event.png) : null;
  editingId = event.id || null;
  $('name').value = event.name;
  $('source').value = event.source;
  $('poses').value = event.poses;
  $('first-delay').value = event.firstDelay ?? defaultEvent.firstDelay;
  $('next-delay').value = event.nextDelay ?? defaultEvent.nextDelay;
  $('review-delay').value = event.reviewDelay ?? defaultEvent.reviewDelay;
  $('template').value = '';
  $('saved').textContent = '';
  setOverlay(event.png, image);
  updateEventPicker();
}

async function saveEvent(event) {
  await query('settings', 'readwrite', store => {
    store.put(event, 'event:' + event.id);
    return store.put(event.id, 'selected-event');
  });
  knownEvents.set(event.id, event);
}

async function selectEvent(id) {
  if (active) return;
  active = true;
  settings.inert = true;
  $('events').disabled = $('new-event').disabled = true;
  try {
    await loadEvent(knownEvents.get(id));
    await query('settings', 'readwrite', store => store.put(editingId, 'selected-event'));
    report();
  } catch (error) {
    updateEventPicker();
    report(error);
  } finally {
    active = false;
    settings.inert = false;
    $('events').disabled = $('new-event').disabled = false;
  }
}

$('events').onchange = () => selectEvent($('events').value);
$('new-event').onclick = () => selectEvent('');

settings.addEventListener('submit', async event => {
  event.preventDefault();
  if (active) return;
  active = true;
  settings.inert = true;
  $('events').disabled = $('new-event').disabled = true;
  $('saved').textContent = '';
  report();
  try {
    const config = {
      id: editingId || crypto.randomUUID(),
      name: $('name').value.trim(), source: $('source').value,
      poses: Number($('poses').value), png,
      firstDelay: Number($('first-delay').value),
      nextDelay: Number($('next-delay').value),
      reviewDelay: Number($('review-delay').value),
    };
    if (!config.name) throw new Error('Indique le nom de l’événement.');
    await saveEvent(config);
    editingId = config.id;
    updateEventPicker();
    if (event.submitter === $('save-event')) {
      $('saved').textContent = 'Réglages enregistrés.';
      return;
    }
    const webcam = config.source === 'webcam';
    if (webcam) {
      if (!navigator.mediaDevices) throw new Error('La webcam nécessite une connexion locale ou HTTPS.');
      stream = await navigator.mediaDevices.getUserMedia({ video: true, audio: false });
      video.srcObject = stream;
    }
    current = config;
    video.hidden = !webcam;
    demo.hidden = webcam;
    sample(demo, 0);
    $('event-title').textContent = config.name;
    show('event');
    if (webcam) await video.play();
  } catch (error) {
    stopCamera();
    show('setup');
    report(error);
  } finally {
    active = false;
    settings.inert = false;
    $('events').disabled = $('new-event').disabled = false;
  }
});

const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
function jpeg(target) {
  return new Promise((resolve, reject) => target.toBlob(blob => {
    if (blob) resolve(blob);
    else reject(new Error('Impossible de produire le fichier JPEG.'));
  }, 'image/jpeg', .94));
}

function capture(index) {
  if (current.source === 'demo') {
    sample(demo, index);
    const frame = canvas(demo.width, demo.height);
    frame.getContext('2d').drawImage(demo, 0, 0);
    return frame;
  }
  if (!video.videoWidth || video.readyState < 2 || !stream?.active) {
    throw new Error('La webcam ne transmet plus d’image. Vérifie sa connexion.');
  }
  const frame = canvas(video.videoWidth, video.videoHeight);
  frame.getContext('2d').drawImage(video, 0, 0);
  return frame;
}

async function reviewFrame(frame) {
  const review = $('review');
  cover(review.getContext('2d'), frame, 0, 0, review.width, review.height);
  video.hidden = demo.hidden = true;
  review.hidden = false;
  await delay(current.reviewDelay * 1000);
  review.hidden = true;
  video.hidden = current.source !== 'webcam';
  demo.hidden = current.source === 'webcam';
}

$('start').onclick = async () => {
  if (active) return;
  active = true;
  $('start').disabled = $('leave').disabled = true;
  report();
  try {
    const frames = [];
    for (let pose = 0; pose < current.poses; pose++) {
      if (current.source === 'demo') sample(demo, pose);
      const countdown = pose === 0 ? current.firstDelay : current.nextDelay;
      for (let seconds = countdown; seconds > 0; seconds--) {
        $('counter').textContent = seconds;
        await delay(1000);
      }
      $('counter').textContent = '';
      const frame = capture(pose);
      frames.push(frame);
      if (current.reviewDelay) await reviewFrame(frame);
    }
    $('counter').textContent = '';
    const montage = canvas(1800, 1200);
    compose(montage, frames, current.poses);
    const session = {
      id: crypto.randomUUID(), time: Date.now(), name: current.name, eventId: current.id,
      montage: await jpeg(montage), originals: await Promise.all(frames.map(jpeg)),
    };
    await query('sessions', 'readwrite', store => store.add(session));
    displaySession(session);
  } catch (error) {
    report(error);
  } finally {
    $('counter').textContent = '';
    $('start').disabled = $('leave').disabled = false;
    active = false;
  }
};

function releaseImages() {
  urls.forEach(url => URL.revokeObjectURL(url));
  urls = [];
}

function localUrl(blob) {
  const url = URL.createObjectURL(blob);
  urls.push(url);
  return url;
}

function displaySession(session) {
  releaseImages();
  const url = localUrl(session.montage);
  $('photo').src = url;
  $('download').href = url;
  $('originals').replaceChildren(...session.originals.map((blob, index) => {
    const link = document.createElement('a');
    link.textContent = 'Photo ' + (index + 1);
    link.download = 'woopbooth-pose-' + (index + 1) + '.jpg';
    link.href = localUrl(blob);
    return link;
  }));
  $('again').hidden = !current;
  show('result');
}

$('again').onclick = () => {
  releaseImages();
  show('event');
};
$('leave').onclick = async () => {
  if (active) return;
  stopCamera();
  current = null;
  releaseImages();
  report();
  show('setup');
  await refreshHistory().catch(report);
};

$('print').onclick = async () => {
  try {
    await $('photo').decode();
    window.print();
  } catch (error) {
    report(error);
  }
};

async function refreshHistory() {
  const records = await query('sessions', 'readonly', store => store.getAllKeys());
  const items = await Promise.all(records.map(id => query('sessions', 'readonly', store => store.get(id))));
  items.sort((a, b) => b.time - a.time);
  $('history').replaceChildren(...items.map(session => {
    const article = document.createElement('article');
    const label = document.createElement('span');
    label.textContent = session.name + ' · ' + new Date(session.time).toLocaleString('fr-FR');
    const button = document.createElement('button');
    button.type = 'button';
    button.textContent = 'Ouvrir le montage';
    button.onclick = () => displaySession(session);
    article.append(label, button);
    return article;
  }));
  if (!items.length) $('history').textContent = 'Aucune session pour le moment.';
}

updatePreview();
settings.inert = true;
try {
  const [values, selected, legacy] = await Promise.all([
    query('settings', 'readonly', store => store.getAll()),
    query('settings', 'readonly', store => store.get('selected-event')),
    query('settings', 'readonly', store => store.get('last')),
  ]);
  knownEvents = new Map(values.filter(value => value?.id).map(value => [value.id, value]));
  if (selected === undefined && legacy) {
    const migrated = { ...defaultEvent, ...legacy, id: crypto.randomUUID() };
    await saveEvent(migrated);
    await loadEvent(migrated);
  } else {
    await loadEvent(knownEvents.get(selected));
  }
} catch (error) {
  report(error);
} finally {
  settings.inert = false;
  $('save-event').hidden = false;
  $('events').disabled = $('new-event').disabled = false;
}
await refreshHistory().catch(report);
