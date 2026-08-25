// make-icons.cjs — 把 deepseek-icon.svg 转成两套多尺寸 .ico（含预览 PNG）
// 用法: node make-icons.cjs
const fs = require('node:fs')
const path = require('node:path')
const sharp = require('C:/Users/razzi/.dsh/profiles/node_modules/sharp')

const dir = __dirname
const svg = fs.readFileSync(path.join(dir, 'deepseek-icon.svg'), 'utf8')

// 原 SVG 在浅色模式下 path 无 fill（继承根元素 fill="none"，会隐形），
// 深色模式才有 path{fill:#fff}。这里显式给出两种变体：
//   light = 黑鲸鱼（浅色托盘/桌面）  dark = 白鲸鱼（深色托盘）
const lightSvg = svg.replace(/<style>[\s\S]*?<\/style>/, '<style>path{fill:#000000}</style>')
const darkSvg = svg.replace(/<style>[\s\S]*?<\/style>/, '<style>path{fill:#ffffff}</style>')

const SIZES = [16, 24, 32, 48, 64, 128, 256]

function writeIco(file, imgs) {
  const count = imgs.length
  const header = Buffer.alloc(6)
  header.writeUInt16LE(0, 0) // reserved
  header.writeUInt16LE(1, 2) // type: icon
  header.writeUInt16LE(count, 4) // count
  const entries = []
  const dataParts = []
  let offset = 6 + 16 * count
  for (const { size, buf } of imgs) {
    const e = Buffer.alloc(16)
    e.writeUInt8(size >= 256 ? 0 : size, 0) // width (0 = 256)
    e.writeUInt8(size >= 256 ? 0 : size, 1) // height
    e.writeUInt8(0, 2) // color count
    e.writeUInt8(0, 3) // reserved
    e.writeUInt16LE(1, 4) // planes
    e.writeUInt16LE(32, 6) // bpp
    e.writeUInt32LE(buf.length, 8) // data size
    e.writeUInt32LE(offset, 12) // data offset
    entries.push(e)
    dataParts.push(buf)
    offset += buf.length
  }
  fs.writeFileSync(file, Buffer.concat([header, ...entries, ...dataParts]))
}

async function render(variant, outIco, previewPng) {
  const imgs = []
  for (const size of SIZES) {
    const png = await sharp(Buffer.from(variant))
      .resize(size, size)
      .png()
      .toBuffer()
    imgs.push({ size, buf: png })
  }
  writeIco(path.join(dir, outIco), imgs)
  await sharp(Buffer.from(variant)).resize(256, 256).png().toFile(path.join(dir, previewPng))
  console.log('OK:', outIco, imgs.length, 'sizes')
}

async function main() {
  await render(lightSvg, 'deepseek-icon-light.ico', '_preview-light.png')
  await render(darkSvg, 'deepseek-icon-dark.ico', '_preview-dark.png')
  console.log('done')
}

main().catch((e) => {
  console.error('FAIL', e)
  process.exit(1)
})
