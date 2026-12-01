#!/bin/bash
set -e
W="$(cygpath -u "${TILY_E2E_DIR:-$TEMP/tily-e2e}")"
F="$W/${1:-fx}"
rm -rf "$F"; mkdir -p "$F/projects"
git init -q --bare -b main "$F/remote.git"
R="$F/projects/demo"
git init -q -b main "$R"; cd "$R"
git config user.name "Trim Test"; git config user.email "trim@test.local"
mkdir -p src docs
printf 'export const a = 1\n' > src/app.ts
printf '# Démo\n\n| Col | Val |\n| --- | --- |\n| a | 1 |\n\n- [x] fait\n\n![logo](logo.png)\n\n```ts\nconst x = 1\n```\n' > docs/README.md
printf '{"name":"demo","value":1}\n' > data.json
printf '<!doctype html><html><head><title>Page demo</title></head><body><h1 id="h">Bonjour</h1><button onclick="document.getElementById(\x27h\x27).textContent=\x27clic\x27">B</button><script>document.title="Page demo ok"</script></body></html>\n' > page.html
printf '\xef\xbb\xbfligne bom\r\nseconde\r\n' > bom.txt
printf '\xff\xfel\x00a\x00t\x00i\x00n\x00\r\x00\n\x00' > utf16.txt
printf 'caf\xe9 cr\xe8me\n' > latin1.txt
printf 'un\r\ndeux\r\n' > crlf.txt
head -c 3000000 /dev/zero | tr '\0' 'a' > big.log
printf '\x00\x01\x02\x03binaire' > blob.bin
printf '\x89PNG\r\n\x1a\n' > /dev/null
node -e "const z=require('zlib');function png(w,h){const raw=Buffer.alloc((w*3+1)*h);for(let y=0;y<h;y++){raw[y*(w*3+1)]=0;for(let x=0;x<w;x++){const o=y*(w*3+1)+1+x*3;raw[o]=122;raw[o+1]=159;raw[o+2]=139}}const crc=(b)=>{let c,t=[];for(let n=0;n<256;n++){c=n;for(let k=0;k<8;k++)c=c&1?0xedb88320^(c>>>1):c>>>1;t[n]=c>>>0}c=0xffffffff;for(const x of b)c=t[(c^x)&255]^(c>>>8);return (c^0xffffffff)>>>0};const chunk=(ty,d)=>{const l=Buffer.alloc(4);l.writeUInt32BE(d.length);const td=Buffer.concat([Buffer.from(ty),d]);const c=Buffer.alloc(4);c.writeUInt32BE(crc(td));return Buffer.concat([l,td,c])};const ih=Buffer.alloc(13);ih.writeUInt32BE(w,0);ih.writeUInt32BE(h,4);ih[8]=8;ih[9]=2;return Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),chunk('IHDR',ih),chunk('IDAT',z.deflateSync(raw)),chunk('IEND',Buffer.alloc(0))])};require('fs').writeFileSync('docs/logo.png',png(40,24))"
printf 'conflit\nbase\n' > conflict.txt
git add -A; git commit -qm "Commit initial"
git remote add origin "file://$(cygpath -m "$F/remote.git")"
git push -q -u origin main
git switch -qc develop; printf 'export const b = 2\n' >> src/app.ts; git commit -qam "Ajouter b"; git push -q -u origin develop
git tag v1.0.0
git switch -qc feature/x; printf 'conflit\nfeature\n' > conflict.txt; git commit -qam "Modifier conflit sur feature"
git switch -q develop; printf 'conflit\ndevelop\n' > conflict.txt; git commit -qam "Modifier conflit sur develop"
git switch -qc feature/y develop; printf 'y\n' > y.txt; git add y.txt; git commit -qm "Ajouter y"
git push -q origin feature/x feature/y develop
git switch -q develop
printf 'stash\n' > stash.txt; git add stash.txt; git stash push -qm "stash de test"
printf 'export const c = 3\n' >> src/app.ts
printf 'nouveau\n' > untracked.txt
mkdir -p "$F/projects/autre" "$F/projects/worktrees" "$F/empty"
cd "$F"; python -m http.server --help >/dev/null 2>&1 && echo py-ok
mkdir -p "$F/web"
cat > "$F/web/index.html" <<'H'
<!doctype html><html><head><title>Page de test</title><meta name="viewport" content="width=device-width"></head>
<body><h1>Test navigateur</h1><input id="champ" aria-label="Champ"><a href="b.html" id="lien">Lien</a>
<button id="open1" onclick="window.open('b.html')">Ouvrir</button>
<script>console.error('erreur de test'); fetch('/absent.json'); document.cookie='trim=1; max-age=86400'; window.tick=0; setInterval(()=>window.tick++,100)</script></body></html>
H
printf '<!doctype html><title>Page B</title><h1>B</h1>' > "$F/web/b.html"
echo FIXTURES_OK
