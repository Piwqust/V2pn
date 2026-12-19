// A picture for a block: whatever the provider picked is drawn anew in the browser, so what goes to the hub is always a
// PNG or a JPEG of a sensible size, without the photo's place and camera in it.
const MOST = 1920;
const LIMIT = 1024 * 1024;
const FILE_LIMIT = 30 * LIMIT;

const toBlob = (canvas, type, quality) => new Promise((resolve) => canvas.toBlob(resolve, type, quality));

/** True when a corner of the picture lets the tile show through: such a one stays PNG. */
function seeThrough(image) {
  const canvas = document.createElement('canvas');
  canvas.width = canvas.height = 48;
  const g = canvas.getContext('2d', { willReadFrequently: true });
  g.drawImage(image, 0, 0, 48, 48);
  const { data } = g.getImageData(0, 0, 48, 48);
  for (let i = 3; i < data.length; i += 4) if (data[i] < 250) return true;
  return false;
}

/**
 * The ground V2pn puts under a logo that is cut out (Scene.Mark in PartnerParts.cs): a white glyph on a pale tab would
 * not be seen. <data> is RGBA. Null for a logo that has a ground of its own, or is neither light nor dark.
 */
export function tileUnder({ data, width, height }) {
  const alpha = (x, y) => data[(y * width + x) * 4 + 3];
  if (width < 2 || height < 2 || Math.max(alpha(0, 0), alpha(width - 1, 0), alpha(0, height - 1), alpha(width - 1, height - 1)) > 24) return null;
  let sum = 0, n = 0;
  for (let i = 0; i < data.length; i += 4) if (data[i + 3] > 128) { sum += (data[i] + data[i + 1] + data[i + 2]) / 765; n++; }
  if (!n) return null;
  return sum / n > 0.55 ? '#18181B' : sum / n < 0.45 ? '#F2F2F4' : null;
}

/** The same for the logo at <url>. */
export async function tileOf(url) {
  try {
    const image = new Image();
    image.src = url;
    await image.decode();
    const canvas = document.createElement('canvas');
    canvas.width = image.naturalWidth;
    canvas.height = image.naturalHeight;
    const g = canvas.getContext('2d', { willReadFrequently: true });
    g.drawImage(image, 0, 0);
    return tileUnder(g.getImageData(0, 0, canvas.width, canvas.height));
  } catch {
    return null;
  }
}

/** {blob, width, height} to upload for <file>; throws with a Russian message a person can act on. */
export async function prepare(file) {
  if (file.size > FILE_LIMIT) throw new Error('Файл больше 30 МБ. Возьмите картинку поменьше.');
  let image;
  try { image = await createImageBitmap(file); } catch { throw new Error('Не получилось открыть картинку. Нужен PNG, JPG или WebP.'); }
  try {
    if (Math.min(image.width, image.height) < 16) throw new Error(`Картинка ${image.width}×${image.height} px слишком маленькая.`);
    const clear = seeThrough(image);
    let scale = Math.min(1, MOST / Math.max(image.width, image.height));
    for (let quality = 0.86; ;) {
      const canvas = document.createElement('canvas');
      canvas.width = Math.max(16, Math.round(image.width * scale));
      canvas.height = Math.max(16, Math.round(image.height * scale));
      const g = canvas.getContext('2d');
      g.imageSmoothingQuality = 'high';
      g.drawImage(image, 0, 0, canvas.width, canvas.height);
      const blob = await toBlob(canvas, clear ? 'image/png' : 'image/jpeg', quality);
      if (!blob) throw new Error('Браузер не смог сохранить картинку. Попробуйте другую.');
      if (blob.size <= LIMIT) return { blob, width: canvas.width, height: canvas.height };
      if (!clear && quality > 0.7) quality -= 0.08; else scale *= 0.8;
      if (Math.max(image.width, image.height) * scale < 200) throw new Error('Картинка не помещается в 1 МБ. Возьмите проще.');
    }
  } finally {
    image.close();
  }
}

/** The name a picture gets in the pack: from what it holds, so the same one is there once. */
export const nameFor = (picture) => `p-${picture.sha256.slice(0, 16)}.${picture.type === 'jpg' ? 'jpg' : 'png'}`;
