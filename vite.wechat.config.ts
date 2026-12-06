import path from 'node:path';
import fs from 'node:fs';
import { fileURLToPath } from 'node:url';
import { defineConfig, type Plugin } from 'vite';

const rootDir = path.dirname(fileURLToPath(import.meta.url));
const BUNDLE_DIR = '.bundle';

/**
 * 严格遵循 pixijs-ts-minigame 微信/鸿蒙真机铁律：
 * 1) 使用 [$\w]+ 兼容 esbuild 压缩后的标识符（如 $k）
 * 2) 剥离 systemCheck / bind-Function / unsafeEvalSupported
 * 3) 构建期强断言：若仍残留 unsafe-eval 报错文本或 ES2020 `??` 语法则立即失败
 */
function pixiWeChatHardeningPlugin(): Plugin {
  return {
    name: 'pixi-wechat-hardening',
    writeBundle(options) {
      const outDir = options.dir || BUNDLE_DIR;
      const bundlePath = path.resolve(outDir, 'game-bundle.js');
      if (!fs.existsSync(bundlePath)) return;
      const code = fs.readFileSync(bundlePath, 'utf8');
      const replacements: Array<[RegExp, string, string]> = [
        [
          /systemCheck\(\)\{if\(![$\w]+\(\)\)throw new Error\("Current environment does not allow unsafe-eval[^}]*\}/g,
          'systemCheck(){}',
          'systemCheck',
        ],
        [
          /Function\("binder","return function \("\+[$\w]+\([$\w]+,","\)\+"\)\{ return binder\.apply\(this,arguments\); \}"\)/g,
          '(function(binder){return function(){return binder.apply(this,arguments)}})',
          'bind-Function',
        ],
        [
          /new Function\("param1","param2","param3","return param1\[param2\] === param3;"\)\(\{a:"b"\},"a","b"\)===!0/g,
          '!1',
          'unsafeEvalSupported',
        ],
      ];
      let patched = code;
      const applied: string[] = [];
      for (const [re, to, name] of replacements) {
        const next = patched.replace(re, to);
        if (next !== patched) applied.push(name);
        patched = next;
      }

      if (patched.includes('does not allow unsafe-eval')) {
        throw new Error('[pixi-wechat-hardening] 仍残留 unsafe-eval 检查，请核对 systemCheck 正则！');
      }

      // 校验微信上传器不支持的空值合并 `??`（字符串内忽略）
      const strippedStrings = patched.replace(/"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'/g, '""');
      if (/\?\?/.test(strippedStrings)) {
        throw new Error('[pixi-wechat-hardening] bundle 含 `??` 空值合并符，请确认 target 为 es2017！');
      }

      fs.writeFileSync(bundlePath, patched, 'utf8');
      console.log(`[pixi-wechat-hardening] Patched: ${applied.join(', ') || 'clean'} (${(patched.length / 1024).toFixed(1)} KB)`);
    },
  };
}

export default defineConfig({
  resolve: {
    dedupe: ['@pixi/core', '@pixi/display', '@pixi/settings', '@pixi/constants', '@pixi/utils'],
  },
  publicDir: false,
  plugins: [pixiWeChatHardeningPlugin()],
  build: {
    // 微信小游戏上传器要求 ES2017（禁止 ?? / ?.）
    target: 'es2017',
    outDir: BUNDLE_DIR,
    assetsInlineLimit: 0,
    lib: {
      entry: path.resolve(rootDir, 'src/wxMain.ts'),
      formats: ['iife'],
      name: 'CreamBubbleHouse',
      fileName: () => 'game-bundle.js',
    },
    rollupOptions: {
      output: { inlineDynamicImports: true },
    },
    minify: 'esbuild',
    emptyOutDir: true,
  },
});
