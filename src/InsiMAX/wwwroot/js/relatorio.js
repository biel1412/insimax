// InsiMAX — emissão de relatórios (PDF com pdfmake, PowerPoint com PptxGenJS)
(function () {
    const R = window.REL;
    if (!R) return;
    const D = R.D;

    const COR = {
        ink: '#1A1612', ink2: '#6B6259', ink3: '#9C9289', line: '#E8E2D9', paper: '#F6F2EC', paper2: '#FAF8F5',
        brand: '#E04A1F', glow: '#F2542D', s1: '#E8590C', s2: '#257DE0', grid: '#EFEAE3', soft: '#FDEDE6'
    };
    const hex = c => c.replace('#', '');
    const nf = new Intl.NumberFormat('pt-BR');
    const pct = (a, b) => b > 0 ? (a / b * 100).toLocaleString('pt-BR', { maximumFractionDigits: a / b * 100 < 10 ? 1 : 0 }) + '%' : '—';
    const variacao = (a, b) => b > 0 ? (a - b) / b : null;

    // ------------------------------------------------------------------ marca
    const simbolo = haste => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 48 48"><rect x="2" y="19" width="9" height="27" rx="2" fill="${haste}"/><circle cx="6.5" cy="8.5" r="5.2" fill="#F2542D"/><polyline points="20,46 20,23 28.5,32 41.5,12 41.5,46" fill="none" stroke="#F2542D" stroke-width="9" stroke-linejoin="round"/></svg>`;
    const SIMB_CLARO = simbolo('#F6F2EC');   // para fundo escuro
    const SIMB_ESCURO = simbolo('#15120F');  // para fundo claro

    function svgPng(svg, px) {
        return new Promise((ok, erro) => {
            const img = new Image();
            img.onload = () => {
                const c = document.createElement('canvas'); c.width = c.height = px;
                c.getContext('2d').drawImage(img, 0, 0, px, px);
                ok(c.toDataURL('image/png'));
            };
            img.onerror = erro;
            img.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg);
        });
    }

    // ------------------------------------------------------------------ gráficos da prévia
    Chart.defaults.font.family = 'Manrope, system-ui, sans-serif';
    Chart.defaults.font.size = 12;
    Chart.defaults.color = COR.ink2;
    Chart.defaults.plugins.legend.display = false;
    Chart.defaults.animation = false;
    Chart.defaults.devicePixelRatio = 2;
    Chart.defaults.locale = 'pt-BR';
    Chart.defaults.maintainAspectRatio = false;

    const eixoV = { grid: { color: COR.grid, drawTicks: false }, border: { display: false }, beginAtZero: true, ticks: { padding: 6 } };
    const eixoC = { grid: { display: false }, border: { display: false }, ticks: { padding: 6, autoSkip: true, maxRotation: 0 } };
    const corta = s => s.length > 20 ? s.slice(0, 19) + '…' : s;

    const cfgBarras = (rotulos, valores, horizontal, cor) => ({
        type: 'bar',
        data: { labels: rotulos.map(corta), datasets: [{ data: valores, backgroundColor: cor || COR.s1, borderRadius: 4, borderSkipped: 'start', maxBarThickness: horizontal ? 16 : 30 }] },
        options: { indexAxis: horizontal ? 'y' : 'x', scales: horizontal ? { x: eixoV, y: { ...eixoC, ticks: { autoSkip: false, color: COR.ink } } } : { y: eixoV, x: eixoC } }
    });
    const CFG = {};
    if (R.MostrarChamados) {
        CFG.rMes = () => cfgBarras(D.ChamadosMes.map(p => p.Rotulo), D.ChamadosMes.map(p => p.Valor));
        CFG.rFluxo = () => cfgBarras(D.PorFluxo.map(p => p.Rotulo.replace('_', ' ')), D.PorFluxo.map(p => p.Valor), true);
        CFG.rCat = () => cfgBarras(D.Categorias.map(p => p.Rotulo), D.Categorias.map(p => p.Valor), true);
        CFG.rSem = () => ({
            type: 'line',
            data: { labels: R.ChamadosSemana.map(p => p.Rotulo), datasets: [{ data: R.ChamadosSemana.map(p => p.Valor), borderColor: COR.s1, backgroundColor: 'rgba(232,89,12,.12)', fill: true, borderWidth: 2, pointRadius: 2.5, pointBackgroundColor: COR.s1, cubicInterpolationMode: 'monotone' }] },
            options: { scales: { y: eixoV, x: { ...eixoC, ticks: { maxTicksLimit: 8, maxRotation: 0 } } } }
        });
    }
    if (R.MostrarQualidade) {
        CFG.rDesv = () => ({
            type: 'bar',
            data: { labels: D.DesviosMesRotulos, datasets: [
                { label: 'Reprovação incorreta', data: D.DesviosMesReprovacao, backgroundColor: COR.s1, borderRadius: 4, borderSkipped: 'start', maxBarThickness: 30, borderColor: '#fff', borderWidth: { top: 2 } },
                { label: 'Aprovação incorreta', data: D.DesviosMesAprovacao, backgroundColor: COR.s2, borderRadius: 4, borderSkipped: 'start', maxBarThickness: 30, borderColor: '#fff', borderWidth: { top: 2 } }] },
            options: { scales: { x: { ...eixoC, stacked: true }, y: { ...eixoV, stacked: true } } }
        });
        CFG.rAut = () => cfgBarras(D.DesviosAutorizacao.map(p => p.Rotulo.replace('_', ' ')), D.DesviosAutorizacao.map(p => p.Valor), true);
        CFG.rCoord = () => cfgBarras(D.DesviosCoordenacao.map(p => p.Rotulo), D.DesviosCoordenacao.map(p => p.Valor), true, COR.s2);
    }
    Object.keys(CFG).forEach(id => { const el = document.getElementById(id); if (el) new Chart(el, CFG[id]()); });

    /** Desenha o gráfico fora da tela no tamanho exato do documento (pontos) e devolve PNG nítido. */
    function imgGrafico(id, w, h) {
        if (!CFG[id]) return null;
        const holder = document.createElement('div');
        holder.style.cssText = `position:fixed;left:-10000px;top:0;width:${w}px;height:${h}px`;
        const c = document.createElement('canvas'); c.width = w; c.height = h; holder.appendChild(c); document.body.appendChild(holder);
        const tam = Chart.defaults.font.size; Chart.defaults.font.size = 8.5;
        const cfg = CFG[id]();
        cfg.options = { ...cfg.options, responsive: false, maintainAspectRatio: false, devicePixelRatio: 3, animation: false };
        const ch = new Chart(c, cfg);
        const url = c.toDataURL('image/png');
        ch.destroy(); holder.remove(); Chart.defaults.font.size = tam;
        return url;
    }
    

    // ------------------------------------------------------------------ indicadores (compartilhados)
    function kpis() {
        const k = [];
        if (R.MostrarChamados) {
            const v = variacao(D.Chamados, D.ChamadosAnterior);
            k.push({ l: 'Chamados', v: nf.format(D.Chamados), s: v === null ? 'sem período anterior' : (v >= 0 ? '▲ ' : '▼ ') + pct(Math.abs(v), 1) + ' vs. anterior' });
            k.push({ l: 'Média por dia útil', v: D.MediaDiaUtil.toLocaleString('pt-BR', { minimumFractionDigits: 1, maximumFractionDigits: 1 }), s: D.Operadores + ' operadores' });
            k.push({ l: 'Com desvio', v: pct(D.ChamadosComDesvio, D.Chamados), s: nf.format(D.ChamadosComDesvio) + ' chamados' });
        }
        if (R.MostrarQualidade) {
            k.push({ l: 'Desvios válidos', v: nf.format(D.Desvios), s: D.DesviosDesconsiderados + ' desconsiderados' });
            k.push({ l: 'Reprovação incorreta', v: pct(D.Reprovacoes, D.Desvios), s: nf.format(D.Reprovacoes) + ' desvios' });
            k.push({ l: 'Aprovação incorreta', v: pct(D.Aprovacoes, D.Desvios), s: nf.format(D.Aprovacoes) + ' desvios' });
        }
        return k;
    }

    function resumoTexto() {
        const l = [`InsiMAX · ${R.Titulo}`, `Período: ${R.Periodo} · ${R.Filtros}`, ''];
        kpis().forEach(k => l.push(`• ${k.l}: ${k.v} (${k.s})`));
        l.push('', 'O que os dados mostram:');
        R.Insights.forEach((t, i) => l.push(`${i + 1}. ${t}`));
        l.push('', 'Pontos de atenção:');
        R.Atencao.forEach(t => l.push(`• ${t}`));
        l.push('', `Gerado em ${R.GeradoEm} por ${R.GeradoPor}.`);
        return l.join('\n');
    }

    function auditar(formato) {
        const f = document.getElementById('audForm');
        if (!f) return;
        const fd = new FormData(f);
        fd.append('formato', formato); fd.append('tipo', R.Titulo); fd.append('periodo', R.Periodo); fd.append('filtros', R.Filtros);
        fetch(f.action, { method: 'POST', body: fd }).catch(() => { });
    }

    function ocupado(btn, on, txt) {
        if (!btn) return;
        if (on) { btn.dataset.html = btn.innerHTML; btn.classList.add('loading'); btn.textContent = txt; }
        else { btn.classList.remove('loading'); btn.innerHTML = btn.dataset.html || btn.innerHTML; }
    }

    // ------------------------------------------------------------------ PDF
    function docPdf() {
        const W = 515;
        const sec = (n, t) => ({ text: [{ text: n + '  ', color: COR.brand, bold: true }, { text: t }], style: 'h2' });
        const cards = kpis();
        const linhasKpi = [];
        for (let i = 0; i < cards.length; i += 3) {
            const row = cards.slice(i, i + 3).map(k => ({
                stack: [{ text: k.l.toUpperCase(), fontSize: 7.5, bold: true, color: COR.ink2, characterSpacing: .4 },
                        { text: k.v, fontSize: 20, bold: true, color: COR.ink, margin: [0, 3, 0, 1] },
                        { text: k.s, fontSize: 8, color: COR.ink3 }],
                fillColor: COR.paper2, margin: [10, 9, 10, 9]
            }));
            while (row.length < 3) row.push({ text: '' });
            linhasKpi.push(row);
        }
        const tabela = (cab, linhas, larguras) => ({
            table: { headerRows: 1, dontBreakRows: true, keepWithHeaderRows: 1, widths: larguras, body: [cab.map((c, i) => ({ text: c, bold: true, color: '#FFFFFF', fillColor: COR.ink, fontSize: 8.5, alignment: i === 0 || (i === 1 && larguras[1] === '*') ? 'left' : 'right' })),
                ...linhas.map((r, ri) => r.map((c, i) => ({ text: String(c), fontSize: 9, alignment: i === 0 || (i === 1 && larguras[1] === '*') ? 'left' : 'right', fillColor: ri % 2 ? COR.paper2 : null })))] },
            layout: { hLineWidth: (i, n) => (i === 0 || i === 1 || i === n.table.body.length) ? 0 : .5, vLineWidth: () => 0, hLineColor: () => COR.line, paddingTop: () => 5, paddingBottom: () => 5, paddingLeft: () => 6, paddingRight: () => 6 },
            margin: [0, 8, 0, 4]
        });
        const fig = (titulo, id, largura, altura) => { const d = imgGrafico(id, largura, altura || (largura > 300 ? 205 : 190)); return d ? { stack: [{ text: titulo, style: 'fig' }, { image: d, width: largura }], margin: [0, 6, 0, 6], unbreakable: true } : null; };

        const content = [
            { columns: [{ svg: SIMB_CLARO, width: 30 }, { text: [{ text: 'insi', color: '#FFFFFF' }, { text: 'max', color: COR.glow }], fontSize: 20, bold: true, margin: [8, 3, 0, 0] }], columnGap: 0 },
            { text: ('RELATÓRIO · ' + R.Periodo).toUpperCase(), color: COR.glow, fontSize: 8.5, bold: true, characterSpacing: 1, margin: [0, 22, 0, 4] },
            { text: R.Titulo, fontSize: 26, bold: true, color: '#FFFFFF' },
            { text: `${R.Filtros} · gerado em ${R.GeradoEm} por ${R.GeradoPor}`, color: '#B7AC9F', fontSize: 9, margin: [0, 6, 0, 0] },
            { text: '', margin: [0, 52, 0, 0] },
            { table: { widths: ['*', '*', '*'], body: linhasKpi }, layout: { hLineWidth: () => 3, vLineWidth: () => 3, hLineColor: () => '#FFFFFF', vLineColor: () => '#FFFFFF', paddingLeft: () => 0, paddingRight: () => 0, paddingTop: () => 0, paddingBottom: () => 0 } },
            sec('01', 'O que os dados mostram'),
            { ol: R.Insights.map(t => ({ text: t, margin: [0, 0, 0, 5] })), markerColor: COR.brand, fontSize: 10 },
            { stack: [sec('02', 'Pontos de atenção'),
              { table: { widths: [3, '*'], body: [[{ text: '', fillColor: COR.brand }, { ul: R.Atencao.map(t => ({ text: t, margin: [0, 0, 0, 4] })), fillColor: '#FFF4EE', margin: [8, 8, 8, 4], markerColor: COR.brand }]] }, layout: 'noBorders' }], unbreakable: true },
        ];
        let n = 3;
        if (R.MostrarChamados) {
            content.push(sec('0' + n++, 'Chamados'));
            content.push(fig('Volume mensal', 'rMes', W));
            content.push({ columns: [fig('Por tipo de fluxo', 'rFluxo', 250), fig('Principais anotações', 'rCat', 250)].filter(Boolean), columnGap: 15 });
            content.push(fig('Volume semanal', 'rSem', W));
            content.push({ text: 'Operadores', style: 'fig', margin: [0, 8, 0, 0] });
            content.push(tabela(['Operador', 'Chamados', '% do total', 'Dias ativos', 'Desvios apontados'],
                D.Operacao.slice(0, 15).map(o => [o.Nome, nf.format(o.Total), pct(o.Total, D.Chamados), o.B, o.A]), ['*', 60, 60, 60, 80]));
            if (D.TopCoops.length) content.push({ text: 'Cooperativas com mais chamados', style: 'fig', margin: [0, 8, 0, 0] },
                tabela(['COOP_PA', 'Chamados', 'Com desvio', 'Desvios na coop'], D.TopCoops.map(c => [c.Nome, nf.format(c.Total), c.B, c.A]), ['*', 70, 70, 90]));
        }
        if (R.MostrarQualidade) {
            content.push({ ...sec('0' + n++, 'Qualidade'), pageBreak: 'before' });
            content.push(fig('Desvios por mês — laranja: reprovação incorreta · azul: aprovação incorreta', 'rDesv', W));
            content.push({ columns: [fig('Por tipo de autorização', 'rAut', 250), fig('Por coordenação', 'rCoord', 250)].filter(Boolean), columnGap: 15 });
            content.push({ text: 'Colaboradores com mais desvios', style: 'fig', margin: [0, 8, 0, 0] });
            content.push(tabela(['Colaborador', 'Liderança', 'Desvios', 'Reprov.', 'Aprov.'], D.TopColaboradores.map(c => [c.Nome, c.Detalhe || '—', c.Total, c.A, c.B]), ['*', '*', 55, 55, 55]));
        }

        return {
            pageSize: 'A4', pageMargins: [40, 58, 40, 50],
            info: { title: `InsiMAX — ${R.Titulo} (${R.Periodo})`, author: R.GeradoPor, creator: 'InsiMAX' },
            background: (p, size) => p === 1 ? { canvas: [{ type: 'rect', x: 0, y: 0, w: size.width, h: 232, color: '#15120F' }, { type: 'rect', x: 0, y: 232, w: size.width, h: 3, color: COR.brand }] } : null,
            header: p => p === 1 ? null : {
                margin: [40, 22, 40, 0],
                columns: [{ svg: SIMB_ESCURO, width: 13 }, { text: [{ text: 'insi' }, { text: 'max', color: COR.brand }], bold: true, fontSize: 10, margin: [5, 0, 0, 0], width: 'auto' },
                          { text: `${R.Titulo} · ${R.Periodo}`, alignment: 'right', fontSize: 8, color: COR.ink3, margin: [0, 2, 0, 0] }]
            },
            footer: (cur, total) => ({ margin: [40, 18, 40, 0], columns: [{ text: 'InsiMAX · Plataforma operacional de chamados e externos', fontSize: 7.5, color: COR.ink3 }, { text: `${cur} / ${total}`, alignment: 'right', fontSize: 7.5, color: COR.ink3 }] }),
            content: content.filter(Boolean),
            styles: {
                h2: { fontSize: 14, bold: true, color: COR.ink, margin: [0, 20, 0, 8] },
                fig: { fontSize: 9, bold: true, color: COR.ink2, margin: [0, 0, 0, 4] }
            },
            defaultStyle: { fontSize: 10, color: COR.ink, lineHeight: 1.25 }
        };
    }

    async function pdfBlob() { return await pdfMake.createPdf(docPdf()).getBlob(); }

    async function baixarPdf(btn) {
        ocupado(btn, true, 'Gerando PDF…');
        try { await pdfMake.createPdf(docPdf()).download(R.NomeArquivo + '.pdf'); auditar('PDF'); }
        catch (e) { console.error(e); alert('Não foi possível gerar o PDF: ' + e.message); }
        finally { ocupado(btn, false); }
    }

    // ------------------------------------------------------------------ PowerPoint
    async function baixarPpt(btn) {
        ocupado(btn, true, 'Gerando PowerPoint…');
        try {
            const logoClaro = await svgPng(SIMB_CLARO, 256), logoEscuro = await svgPng(SIMB_ESCURO, 256);
            const p = new PptxGenJS();
            p.layout = 'LAYOUT_WIDE'; p.author = R.GeradoPor; p.company = 'InsiMAX'; p.title = `${R.Titulo} — ${R.Periodo}`;
            const F = 'Segoe UI';
            p.defineSlideMaster({
                title: 'IMX', background: { color: 'FFFFFF' },
                objects: [
                    { rect: { x: 0, y: 0, w: 13.333, h: 0.07, fill: { color: hex(COR.brand) } } },
                    { image: { x: 0.55, y: 0.33, w: 0.3, h: 0.3, data: logoEscuro } },
                    { text: { text: 'insi', options: { x: 0.92, y: 0.28, w: 0.5, h: 0.4, inset: 0, fontFace: F, fontSize: 15, bold: true, color: '15120F' } } },
                    { text: { text: 'max', options: { x: 1.255, y: 0.28, w: 0.6, h: 0.4, inset: 0, fontFace: F, fontSize: 15, bold: true, color: hex(COR.brand) } } },
                    { text: { text: `${R.Titulo} · ${R.Periodo}`, options: { x: 7.3, y: 0.3, w: 5.5, h: 0.35, fontFace: F, fontSize: 10, color: hex(COR.ink3), align: 'right' } } },
                    { line: { x: 0.55, y: 6.95, w: 12.23, h: 0, line: { color: hex(COR.line), width: 0.75 } } },
                    { text: { text: 'InsiMAX · Plataforma operacional de chamados e externos', options: { x: 0.55, y: 7.0, w: 8, h: 0.3, fontFace: F, fontSize: 9, color: hex(COR.ink3) } } }
                ],
                slideNumber: { x: 12.3, y: 7.0, w: 0.5, h: 0.3, fontFace: F, fontSize: 9, color: hex(COR.ink3), align: 'right' }
            });
            const titulo = (s, kicker, t) => {
                s.addText(kicker.toUpperCase(), { x: 0.55, y: 0.85, w: 12, h: 0.3, fontFace: F, fontSize: 10, bold: true, color: hex(COR.brand), charSpacing: 2 });
                s.addText(t, { x: 0.55, y: 1.12, w: 12.2, h: 0.65, fontFace: F, fontSize: 28, bold: true, color: hex(COR.ink) });
            };
            const graf = { fontFace: F, catAxisLabelFontFace: F, valAxisLabelFontFace: F, catAxisLabelFontSize: 11, valAxisLabelFontSize: 10, catAxisLabelColor: hex(COR.ink2), valAxisLabelColor: hex(COR.ink3),
                valGridLine: { color: hex(COR.grid), size: 0.75 }, catGridLine: { style: 'none' }, valAxisLineShow: false, catAxisLineShow: false, showLegend: false,
                showValue: true, dataLabelFontSize: 10, dataLabelColor: hex(COR.ink), dataLabelFontFace: F, barGapWidthPct: 55 };
            const horiz = (s, pts, opts) => s.addChart(p.ChartType.bar, [{ name: 'Total', labels: pts.map(x => x.Rotulo.replace('_', ' ')), values: pts.map(x => x.Valor) }],
                { ...graf, barDir: 'bar', catAxisOrientation: 'maxMin', chartColors: [hex(opts.cor || COR.s1)], valAxisHidden: true, valGridLine: { style: 'none' }, ...opts.pos });

            // 1. Capa
            let s = p.addSlide();
            s.background = { color: '15120F' };
            s.addShape(p.ShapeType.rect, { x: 0, y: 7.28, w: 13.333, h: 0.22, fill: { color: hex(COR.brand) } });
            s.addImage({ x: 0.8, y: 0.8, w: 0.75, h: 0.75, data: logoClaro });
            s.addText([{ text: 'insi', options: { color: 'FFFFFF' } }, { text: 'max', options: { color: hex(COR.glow) } }], { x: 1.68, y: 0.78, w: 4, h: 0.8, fontFace: F, fontSize: 34, bold: true });
            s.addText(('Relatório · ' + R.Periodo).toUpperCase(), { x: 0.8, y: 3.0, w: 11, h: 0.4, fontFace: F, fontSize: 13, bold: true, color: hex(COR.glow), charSpacing: 3 });
            s.addText(R.Titulo, { x: 0.8, y: 3.4, w: 11.5, h: 1.2, fontFace: F, fontSize: 46, bold: true, color: 'FFFFFF' });
            s.addText(`${R.Filtros}\nGerado em ${R.GeradoEm} por ${R.GeradoPor}`, { x: 0.8, y: 4.75, w: 11, h: 0.8, fontFace: F, fontSize: 14, color: 'B7AC9F', valign: 'top' });

            // 2. Resumo executivo
            s = p.addSlide({ masterName: 'IMX' });
            titulo(s, 'Resumo executivo', 'Os números do período');
            const ks = kpis(), cw = 3.95, ch = 1.45;
            ks.forEach((k, i) => {
                const x = 0.55 + (i % 3) * (cw + 0.19), y = 2.0 + Math.floor(i / 3) * (ch + 0.2);
                s.addShape(p.ShapeType.rect, { x, y, w: cw, h: ch, fill: { color: hex(COR.paper2) }, line: { color: hex(COR.line), width: 0.75 } });
                s.addShape(p.ShapeType.rect, { x, y, w: 0.07, h: ch, fill: { color: hex(COR.brand) }, line: { color: hex(COR.brand), width: 0 } });
                s.addText(k.l.toUpperCase(), { x: x + 0.25, y: y + 0.15, w: cw - 0.4, h: 0.3, fontFace: F, fontSize: 10, bold: true, color: hex(COR.ink2), charSpacing: 1 });
                s.addText(k.v, { x: x + 0.25, y: y + 0.45, w: cw - 0.4, h: 0.6, fontFace: F, fontSize: 30, bold: true, color: hex(COR.ink) });
                s.addText(k.s, { x: x + 0.25, y: y + 1.02, w: cw - 0.4, h: 0.3, fontFace: F, fontSize: 11, color: hex(COR.ink3) });
            });
            const yIns = 2.0 + Math.ceil(ks.length / 3) * (ch + 0.2) + 0.1;
            s.addText(R.Insights.slice(0, 3).map(t => ({ text: t, options: { bullet: { code: '25A0' }, paraSpaceAfter: 6 } })),
                { x: 0.55, y: yIns, w: 12.2, h: 6.8 - yIns, fontFace: F, fontSize: 13, color: hex(COR.ink), valign: 'top' });

            // 3+. Chamados
            if (R.MostrarChamados && D.Chamados > 0) {
                s = p.addSlide({ masterName: 'IMX' });
                titulo(s, 'Chamados', 'Volume de chamados ao longo do período');
                s.addChart(p.ChartType.bar, [{ name: 'Chamados', labels: D.ChamadosMes.map(x => x.Rotulo), values: D.ChamadosMes.map(x => x.Valor) }],
                    { ...graf, x: 0.55, y: 1.95, w: 8.3, h: 4.8, barDir: 'col', chartColors: [hex(COR.s1)] });
                s.addShape(p.ShapeType.rect, { x: 9.15, y: 1.95, w: 3.63, h: 4.8, fill: { color: hex(COR.paper2) }, line: { color: hex(COR.line), width: 0.75 } });
                s.addText([{ text: 'Leitura', options: { bold: true, color: hex(COR.brand), fontSize: 12, breakLine: true } },
                           ...R.Insights.slice(0, 2).map(t => ({ text: t, options: { fontSize: 13, paraSpaceBefore: 8, breakLine: true } }))],
                    { x: 9.35, y: 2.1, w: 3.25, h: 4.5, fontFace: F, color: hex(COR.ink), valign: 'top' });

                s = p.addSlide({ masterName: 'IMX' });
                titulo(s, 'Chamados', 'Onde está a demanda');
                s.addText('Por tipo de fluxo', { x: 0.55, y: 1.85, w: 6, h: 0.35, fontFace: F, fontSize: 13, bold: true, color: hex(COR.ink2) });
                horiz(s, D.PorFluxo, { pos: { x: 0.55, y: 2.2, w: 6, h: 4.6 } });
                s.addText('Principais anotações', { x: 6.8, y: 1.85, w: 6, h: 0.35, fontFace: F, fontSize: 13, bold: true, color: hex(COR.ink2) });
                horiz(s, D.Categorias, { pos: { x: 6.8, y: 2.2, w: 6, h: 4.6 } });

                s = p.addSlide({ masterName: 'IMX' });
                titulo(s, 'Chamados', 'Operadores e cooperativas');
                const cab = (t, al) => ({ text: t, options: { bold: true, color: 'FFFFFF', fill: { color: '15120F' }, align: al || 'right' } });
                s.addTable([[cab('Operador', 'left'), cab('Chamados'), cab('% do total'), cab('Dias ativos')],
                    ...D.Operacao.slice(0, 10).map(o => [o.Nome, nf.format(o.Total), pct(o.Total, D.Chamados), String(o.B)].map((v, i) => ({ text: String(v), options: { align: i ? 'right' : 'left' } })))],
                    { x: 0.55, y: 1.95, w: 7.2, colW: [3.3, 1.3, 1.3, 1.3], fontFace: F, fontSize: 11, color: hex(COR.ink), border: { type: 'solid', color: hex(COR.line), pt: 0.5 }, rowH: 0.36 });
                if (D.TopCoops.length) s.addTable([[cab('COOP_PA', 'left'), cab('Chamados')],
                    ...D.TopCoops.map(c => [{ text: c.Nome, options: { align: 'left' } }, { text: nf.format(c.Total), options: { align: 'right' } }])],
                    { x: 8.2, y: 1.95, w: 4.58, colW: [2.6, 1.98], fontFace: F, fontSize: 11, color: hex(COR.ink), border: { type: 'solid', color: hex(COR.line), pt: 0.5 }, rowH: 0.36 });
            }

            // Qualidade
            if (R.MostrarQualidade && D.Desvios > 0) {
                s = p.addSlide({ masterName: 'IMX' });
                titulo(s, 'Qualidade', 'Desvios de inspeção por mês');
                s.addChart(p.ChartType.bar, [
                    { name: 'Reprovação incorreta', labels: D.DesviosMesRotulos, values: D.DesviosMesReprovacao },
                    { name: 'Aprovação incorreta', labels: D.DesviosMesRotulos, values: D.DesviosMesAprovacao }],
                    { ...graf, x: 0.55, y: 1.95, w: 8.3, h: 4.8, barDir: 'col', barGrouping: 'stacked', chartColors: [hex(COR.s1), hex(COR.s2)], showLegend: true, legendPos: 'b', legendFontFace: F, legendFontSize: 11, showValue: false });
                horiz(s, D.DesviosAutorizacao, { pos: { x: 9.1, y: 2.2, w: 3.7, h: 4.6 } });
                s.addText('Por autorização', { x: 9.1, y: 1.85, w: 3.7, h: 0.35, fontFace: F, fontSize: 13, bold: true, color: hex(COR.ink2) });

                s = p.addSlide({ masterName: 'IMX' });
                titulo(s, 'Qualidade', 'Colaboradores e coordenações');
                const cab = (t, al) => ({ text: t, options: { bold: true, color: 'FFFFFF', fill: { color: '15120F' }, align: al || 'right' } });
                s.addTable([[cab('Colaborador', 'left'), cab('Liderança', 'left'), cab('Desvios'), cab('Reprov.'), cab('Aprov.')],
                    ...D.TopColaboradores.map(c => [c.Nome, c.Detalhe || '—', c.Total, c.A, c.B].map((v, i) => ({ text: String(v), options: { align: i > 1 ? 'right' : 'left' } })))],
                    { x: 0.55, y: 1.95, w: 7.6, colW: [2.6, 2.1, 0.96, 0.97, 0.97], fontFace: F, fontSize: 11, color: hex(COR.ink), border: { type: 'solid', color: hex(COR.line), pt: 0.5 }, rowH: 0.38 });
                s.addText('Por coordenação', { x: 8.5, y: 1.85, w: 4.3, h: 0.35, fontFace: F, fontSize: 13, bold: true, color: hex(COR.ink2) });
                horiz(s, D.DesviosCoordenacao, { cor: COR.s2, pos: { x: 8.5, y: 2.2, w: 4.3, h: 4.6 } });
            }

            // O que os dados mostram (quebra em mais de um slide se precisar)
            for (let i = 0; i < R.Insights.length; i += 6) {
                s = p.addSlide({ masterName: 'IMX' });
                titulo(s, 'Conhecimento', 'O que os dados mostram' + (R.Insights.length > 6 ? ` (${i / 6 + 1}/${Math.ceil(R.Insights.length / 6)})` : ''));
                s.addText(R.Insights.slice(i, i + 6).map((t, j) => ({ text: t, options: { bullet: { type: 'number', startAt: i + 1 }, paraSpaceAfter: 10, indentLevel: 0 } })),
                    { x: 0.55, y: 1.95, w: 12.2, h: 4.85, fontFace: F, fontSize: 15, color: hex(COR.ink), valign: 'top' });
            }

            // Pontos de atenção
            s = p.addSlide({ masterName: 'IMX' });
            titulo(s, 'Próximos passos', 'Pontos de atenção');
            R.Atencao.slice(0, 6).forEach((t, i) => {
                const y = 1.95 + i * 0.8;
                s.addShape(p.ShapeType.rect, { x: 0.55, y, w: 12.23, h: 0.66, fill: { color: 'FFF4EE' }, line: { color: 'FFF4EE', width: 0 } });
                s.addShape(p.ShapeType.rect, { x: 0.55, y, w: 0.08, h: 0.66, fill: { color: hex(COR.brand) }, line: { color: hex(COR.brand), width: 0 } });
                s.addText(t, { x: 0.8, y, w: 11.9, h: 0.66, fontFace: F, fontSize: 14, color: hex(COR.ink), valign: 'middle' });
            });

            await p.writeFile({ fileName: R.NomeArquivo + '.pptx' });
            auditar('PowerPoint');
        } catch (e) { console.error(e); alert('Não foi possível gerar o PowerPoint: ' + e.message); }
        finally { ocupado(btn, false); }
    }

    // ------------------------------------------------------------------ Encaminhar
    function abrirEnvio() {
        let dlg = document.getElementById('dlgEnvio');
        if (!dlg) {
            dlg = document.createElement('dialog');
            dlg.id = 'dlgEnvio'; dlg.className = 'dlg';
            const podeCompartilhar = !!(navigator.canShare && navigator.canShare({ files: [new File(['x'], 'x.pdf', { type: 'application/pdf' })] }));
            dlg.innerHTML = `
                <form method="dialog" class="dlg-x"><button aria-label="Fechar">×</button></form>
                <h3>Encaminhar relatório</h3>
                <p class="muted">${R.Titulo} · ${R.Periodo}</p>
                <div class="dlg-ops">
                    ${podeCompartilhar ? '<button type="button" class="dlg-op" data-op="share"><b>Compartilhar com o PDF anexado</b><small>Abre o compartilhamento do sistema: Teams, e-mail, WhatsApp…</small></button>' : ''}
                    <button type="button" class="dlg-op" data-op="mail"><b>Enviar por e-mail</b><small>Baixa o PDF e abre um e-mail com o resumo pronto — é só anexar o arquivo.</small></button>
                    <button type="button" class="dlg-op" data-op="copy"><b>Copiar resumo</b><small>Copia indicadores, leitura e pontos de atenção para colar no Teams ou WhatsApp.</small></button>
                </div>
                <p class="dlg-msg" role="status"></p>`;
            document.body.appendChild(dlg);
            const msg = dlg.querySelector('.dlg-msg');
            dlg.querySelectorAll('.dlg-op').forEach(b => b.addEventListener('click', async () => {
                const op = b.dataset.op;
                try {
                    if (op === 'share') {
                        msg.textContent = 'Gerando PDF…';
                        const blob = await pdfBlob();
                        const file = new File([blob], R.NomeArquivo + '.pdf', { type: 'application/pdf' });
                        await navigator.share({ files: [file], title: `InsiMAX — ${R.Titulo}`, text: `${R.Titulo} · ${R.Periodo}` });
                        auditar('Compartilhado (PDF)'); msg.textContent = 'Relatório compartilhado.';
                    } else if (op === 'mail') {
                        await pdfMake.createPdf(docPdf()).download(R.NomeArquivo + '.pdf');
                        const assunto = `InsiMAX — ${R.Titulo} (${R.Periodo})`;
                        const corpo = resumoTexto() + '\n\n(O relatório completo em PDF está anexo.)';
                        window.location.href = `mailto:?subject=${encodeURIComponent(assunto)}&body=${encodeURIComponent(corpo.slice(0, 1800))}`;
                        auditar('E-mail (PDF)'); msg.textContent = 'PDF baixado. Anexe o arquivo no e-mail que abriu.';
                    } else {
                        await navigator.clipboard.writeText(resumoTexto());
                        auditar('Resumo copiado'); msg.textContent = 'Resumo copiado. Cole no Teams, WhatsApp ou e-mail.';
                    }
                } catch (e) { if (e.name !== 'AbortError') msg.textContent = 'Não foi possível concluir: ' + e.message; }
            }));
        }
        dlg.querySelector('.dlg-msg').textContent = '';
        dlg.showModal();
    }

    document.getElementById('btnPdf')?.addEventListener('click', e => baixarPdf(e.currentTarget));
    document.getElementById('btnPpt')?.addEventListener('click', e => baixarPpt(e.currentTarget));
    document.getElementById('btnEnviar')?.addEventListener('click', abrirEnvio);
    window.__insimax = { docPdf, baixarPpt, resumoTexto };
})();
