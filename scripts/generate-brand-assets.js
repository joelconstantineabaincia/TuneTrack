const fs = require('fs');
const path = require('path');
const sharp = require('sharp');

const root = path.resolve(__dirname, '..');
const wwwroot = path.join(root, 'src', 'TuneTrack', 'wwwroot');
const logoMarkPath = path.join(wwwroot, 'brand', 'logo-mark.svg');

function buildBackedIconSvg(markInnerSvg, size, radius, padding) {
  const innerSize = size - padding * 2;
  const scale = innerSize / 64;
  return `<svg xmlns="http://www.w3.org/2000/svg" width="${size}" height="${size}" viewBox="0 0 ${size} ${size}" fill="none">
  <rect width="${size}" height="${size}" rx="${radius}" fill="#09090B" />
  <g transform="translate(${padding}, ${padding}) scale(${scale})">
    ${markInnerSvg}
  </g>
</svg>`;
}

function buildOgCardSvg(markInnerSvg) {
  return `<svg xmlns="http://www.w3.org/2000/svg" width="1200" height="630" viewBox="0 0 1200 630" fill="none">
  <defs>
    <radialGradient id="glow" cx="22%" cy="35%" r="55%">
      <stop offset="0%" stop-color="#10B981" stop-opacity="0.22" />
      <stop offset="100%" stop-color="#09090B" stop-opacity="0" />
    </radialGradient>
  </defs>
  <rect width="1200" height="630" fill="#09090B" />
  <rect width="1200" height="630" fill="url(#glow)" />
  <rect x="48" y="48" width="1104" height="534" rx="24" stroke="#FFFFFF" stroke-opacity="0.08" stroke-width="2" />

  <g transform="translate(110, 180) scale(2.2)">
    ${markInnerSvg}
  </g>

  <text x="295" y="255" fill="#FAFAFA" font-family="Inter, Segoe UI, Arial, sans-serif" font-size="82" font-weight="700" letter-spacing="-2">TuneTrack</text>
  <text x="295" y="328" fill="#A1A1AA" font-family="Inter, Segoe UI, Arial, sans-serif" font-size="32" font-weight="500">Playlist Diversity Analyzer &amp; Track Discovery</text>

  <g transform="translate(295, 390)">
    <rect x="0" y="0" width="186" height="44" rx="10" fill="#10B981" fill-opacity="0.14" stroke="#10B981" stroke-opacity="0.35" />
    <text x="93" y="29" text-anchor="middle" fill="#34D399" font-family="Inter, Segoe UI, Arial, sans-serif" font-size="20" font-weight="600">Genre Balance</text>

    <rect x="206" y="0" width="194" height="44" rx="10" fill="#FFFFFF" fill-opacity="0.06" stroke="#FFFFFF" stroke-opacity="0.12" />
    <text x="303" y="29" text-anchor="middle" fill="#E4E4E7" font-family="Inter, Segoe UI, Arial, sans-serif" font-size="20" font-weight="600">Artist Variety</text>

    <rect x="420" y="0" width="182" height="44" rx="10" fill="#FFFFFF" fill-opacity="0.06" stroke="#FFFFFF" stroke-opacity="0.12" />
    <text x="511" y="29" text-anchor="middle" fill="#E4E4E7" font-family="Inter, Segoe UI, Arial, sans-serif" font-size="20" font-weight="600">Era Spread</text>
  </g>
</svg>`;
}

async function main() {
  const rawSvg = fs.readFileSync(logoMarkPath, 'utf8');
  const innerMatch = rawSvg.match(/<svg[^>]*>([\s\S]*?)<\/svg>/i);
  if (!innerMatch) {
    throw new Error('Unable to extract SVG inner markup from logo-mark.svg');
  }
  const markInnerSvg = innerMatch[1].trim();

  const icon32Svg = buildBackedIconSvg(markInnerSvg, 32, 7, 4);
  await sharp(Buffer.from(icon32Svg)).png().toFile(path.join(wwwroot, 'favicon-32x32.png'));
  await sharp(Buffer.from(icon32Svg)).png().toFile(path.join(wwwroot, 'favicon.png'));

  const appleSvg = buildBackedIconSvg(markInnerSvg, 180, 0, 34);
  await sharp(Buffer.from(appleSvg)).png().toFile(path.join(wwwroot, 'apple-touch-icon.png'));

  const icon192Svg = buildBackedIconSvg(markInnerSvg, 192, 36, 36);
  await sharp(Buffer.from(icon192Svg)).png().toFile(path.join(wwwroot, 'icon-192.png'));

  const icon512Svg = buildBackedIconSvg(markInnerSvg, 512, 96, 96);
  await sharp(Buffer.from(icon512Svg)).png().toFile(path.join(wwwroot, 'icon-512.png'));

  const ogSvg = buildOgCardSvg(markInnerSvg);
  await sharp(Buffer.from(ogSvg)).png().toFile(path.join(wwwroot, 'brand', 'og-image.png'));

  console.log('Generated favicon-32x32.png, favicon.png, apple-touch-icon.png, icon-192.png, icon-512.png, brand/og-image.png');
}

main().catch(err => {
  console.error(err);
  process.exit(1);
});
