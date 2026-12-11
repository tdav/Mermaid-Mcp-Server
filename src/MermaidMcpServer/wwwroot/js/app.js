const root = document.documentElement;
const editor = document.getElementById('code');
const examples = document.getElementById('examples');
const theme = document.getElementById('theme-toggle');
const canvas = document.getElementById('canvas');
const status = document.getElementById('status');
const svgButton = document.getElementById('export-svg');
const pngButton = document.getElementById('export-png');

let previewUrl;
let previewRequest;
let exampleRequest;
let pendingPreview;
let previewInput;
let exportingPng = false;

function setStatus(message, error = false) {
  status.textContent = message;
  status.classList.toggle('diagram-error', error);
}

function updateExportButtons() {
  svgButton.disabled = !previewInput;
  pngButton.disabled = !previewInput || exportingPng;
}

function replacePreview(blob) {
  canvas.replaceChildren();
  if (previewUrl) URL.revokeObjectURL(previewUrl);
  previewUrl = blob ? URL.createObjectURL(blob) : undefined;
  if (!previewUrl) return;

  const image = new Image();
  image.src = previewUrl;
  image.alt = 'Rendered diagram';
  canvas.append(image);
}

async function requestImage(path, input, signal) {
  const response = await fetch(path, { method: 'POST', body: input, signal });
  if (!response.ok) {
    const message = response.headers.get('content-type')?.startsWith('text/plain')
      ? await response.text()
      : `Rendering failed (${response.status}).`;
    throw new Error(message);
  }
  return response.blob();
}

function queuePreview(delay = 0) {
  clearTimeout(pendingPreview);
  previewRequest?.abort();
  previewInput = undefined;
  updateExportButtons();
  canvas.setAttribute('aria-busy', 'true');
  pendingPreview = setTimeout(renderPreview, delay);
}

async function renderPreview() {
  const controller = new AbortController();
  previewRequest = controller;
  if (!editor.value.trim()) {
    replacePreview();
    setStatus('Enter diagram source to preview it.');
    canvas.setAttribute('aria-busy', 'false');
    return;
  }

  const input = new URLSearchParams({ code: editor.value, theme: root.dataset.theme });
  setStatus('Rendering…');
  try {
    const image = await requestImage('/render', input, controller.signal);
    if (controller.signal.aborted) return;
    replacePreview(image);
    previewInput = input;
    setStatus('');
    updateExportButtons();
  } catch (error) {
    if (controller.signal.aborted) return;
    replacePreview();
    setStatus(error.message, true);
  } finally {
    if (!controller.signal.aborted) canvas.setAttribute('aria-busy', 'false');
  }
}

function download(url, filename) {
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  link.click();
}

svgButton.addEventListener('click', () => download(previewUrl, 'diagram.svg'));
pngButton.addEventListener('click', async () => {
  const input = previewInput;
  exportingPng = true;
  pngButton.textContent = 'Exporting PNG…';
  updateExportButtons();
  try {
    const image = await requestImage('/render/png', input);
    const url = URL.createObjectURL(image);
    download(url, 'diagram.png');
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  } catch (error) {
    if (input === previewInput) setStatus(error.message, true);
  } finally {
    exportingPng = false;
    pngButton.textContent = 'Download PNG';
    updateExportButtons();
  }
});

editor.addEventListener('input', () => {
  exampleRequest?.abort();
  examples.value = '';
  queuePreview(300);
});

theme.addEventListener('click', () => {
  const dark = root.dataset.theme !== 'dark';
  root.dataset.theme = dark ? 'dark' : 'light';
  theme.setAttribute('aria-pressed', String(dark));
  queuePreview();
});

examples.addEventListener('change', async () => {
  exampleRequest?.abort();
  if (!examples.value) return;
  const controller = new AbortController();
  exampleRequest = controller;
  try {
    const response = await fetch('/examples/' + encodeURIComponent(examples.value), { signal: controller.signal });
    if (!response.ok) throw new Error('Could not load the example.');
    const code = await response.text();
    if (controller.signal.aborted) return;
    editor.value = code;
    queuePreview();
  } catch (error) {
    if (!controller.signal.aborted) setStatus(error.message, true);
  }
});

const sharedCode = new URLSearchParams(location.search).get('code');
if (sharedCode) {
  try {
    const base64 = sharedCode.replace(/-/g, '+').replace(/_/g, '/');
    const bytes = Uint8Array.from(atob(base64), char => char.charCodeAt(0));
    editor.value = new TextDecoder('utf-8', { fatal: true }).decode(bytes);
  } catch {
    // Keep the default example when the shared link has invalid data.
  }
}
queuePreview();
