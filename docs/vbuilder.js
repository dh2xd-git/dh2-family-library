/* =====================================================================
   dh2 Family Library — vbuilder.js
   "Builder trực quan": builder lưu dạng JSON trong docs/builders.json (mục "visual"),
   tạo bằng trang builder.html, không cần viết JavaScript.
   Mỗi kích thước / vị trí là SỐ hoặc CÔNG THỨC theo tham số, ví dụ: W/2 - 25, H - FRAME/2,
   sin(rad(ANGLE)) * LEAF_W, (i % 2 ? -1 : 1) * ANGLE
   Biến có sẵn: các khoá tham số, i (số thứ tự khi lặp, từ 0), n (số lần lặp).
   Hàm: sin cos tan asin acos atan2 sqrt abs min max round floor ceil rad deg PI
   ===================================================================== */
(function (root) {
  const FN = {
    sin: Math.sin, cos: Math.cos, tan: Math.tan, asin: Math.asin, acos: Math.acos, atan2: Math.atan2,
    sqrt: Math.sqrt, abs: Math.abs, min: Math.min, max: Math.max, round: Math.round, floor: Math.floor, ceil: Math.ceil,
    rad: d => d * Math.PI / 180, deg: r => r * 180 / Math.PI, PI: Math.PI
  };
  const RESERVED = new Set([...Object.keys(FN), 'i', 'n', 'true', 'false']);
  const SAFE = /^[\w\s+\-*/%().,<>=!?:&|]*$/;   // không có dấu nháy, ngoặc vuông, ngoặc nhọn => không chạy được code lạ
  const cache = new Map();

  /** Biên dịch công thức -> hàm(vars). Ném lỗi tiếng Việt nếu sai. */
  function compile(expr, keys) {
    const src = String(expr ?? '').trim();
    if (src === '') return () => 0;
    const ck = keys.join(',') + '|' + src;
    if (cache.has(ck)) return cache.get(ck);
    if (!SAFE.test(src)) throw new Error('Có ký tự không dùng được trong công thức');
    for (const id of src.match(/\b[A-Za-z_]\w*\b/g) || [])
      if (!RESERVED.has(id) && !keys.includes(id)) throw new Error('Không có tham số "' + id + '"');
    const names = [...Object.keys(FN), ...keys, 'i', 'n'];
    let f;
    try { f = new Function(...names, '"use strict"; return (' + src + ');'); }
    catch (e) { throw new Error('Công thức sai cú pháp'); }
    const fv = Object.values(FN);
    const fn = vars => f(...fv, ...keys.map(k => vars[k]), vars.i ?? 0, vars.n ?? 1);
    cache.set(ck, fn);
    return fn;
  }

  const validKey = k => /^[A-Za-z_]\w*$/.test(k) && !RESERVED.has(k);
  const num = x => (Number.isFinite(+x) ? +x : 0);
  const BOX_F = ['x', 'y', 'z', 'dx', 'dy', 'dz', 'rx', 'ry', 'rz'];
  const CYL_F = ['x', 'y', 'z', 'r', 'len'];

  /** Vẽ danh sách khối. k = bộ dựng (k.box, k.cyl). onShape(mesh, shapeIndex, i) tuỳ chọn. Trả về danh sách lỗi. */
  function draw(def, v, k, onShape) {
    const keys = (def.params || []).map(p => p.key);
    const errors = [];
    (def.shapes || []).forEach((s, si) => {
      const ev = (field, vars) => {
        try { return compile(s[field], keys)(vars); }
        catch (e) { errors.push({ si, field, msg: e.message }); return 0; }
      };
      if (s.hidden) return;
      let n = 1;
      if (String(s.repeat ?? '').trim() !== '') n = Math.max(0, Math.min(500, Math.floor(num(ev('repeat', { ...v, i: 0, n: 1 })))));
      for (let i = 0; i < n; i++) {
        const vars = { ...v, i, n };
        if (String(s.if ?? '').trim() !== '' && !ev('if', vars)) continue;
        const g = f => num(ev(f, vars));
        const R = Math.PI / 180;
        let mesh;
        if (s.type === 'box') mesh = k.box(g('x'), g('y'), g('z'), g('dx'), g('dy'), g('dz'), s.color || 'body', [g('rx') * R, g('ry') * R, g('rz') * R]);
        else mesh = k.cyl(g('x'), g('y'), g('z'), g('r'), g('len'), s.axis || 'z', s.color || 'conn', s.type === 'cone' ? g('r2') : undefined);
        if (onShape && mesh) onShape(mesh, si, i);
      }
    });
    return errors;
  }

  /** Đổi định nghĩa JSON thành builder dùng được trong index.html. */
  function toBuilder(def) {
    const params = (def.params || []).map(p => p.type === 'bool'
      ? { key: p.key, def: !!p.def, g: p.group || 'Tham số', type: 'bool', label: p.label || p.key, hidden: !!p.hidden }
      : { key: p.key, def: num(p.def), g: p.group || 'Tham số', type: 'num', label: p.label || p.key,
          min: p.min ?? -1e6, max: p.max ?? 1e6, step: p.step ?? 1, unit: p.unit ?? 'mm', hidden: !!p.hidden });
    const dims = params.filter(p => p.type === 'num').slice(0, 3);
    return {
      title: def.title || def.id, params, visual: true,
      build(v, k) { const errs = draw(def, v, k); if (errs.length) console.warn('builder ' + def.id, errs); },
      label: v => dims.map(p => v[p.key]).join('x')
    };
  }

  /** Quy tắc nối builder trực quan với family: match theo tên file, map từ "revit" của từng tham số. */
  function toRule(def) {
    const map = {};
    for (const p of def.params || []) if (p.revit) map[p.key] = p.revit;
    return { match: def.match || '^$', builder: 'v:' + def.id, map };
  }

  root.VB = { compile, draw, toBuilder, toRule, validKey, BOX_F, CYL_F, FN: Object.keys(FN) };
})(window);
