(function () {
    const D = window.DASH;
    if (!D || !window.Chart) return;

    const css = getComputedStyle(document.documentElement);
    const v = n => css.getPropertyValue(n).trim();
    const C = {
        s1: v('--series-1') || '#257de0', s2: v('--series-2') || '#f47230', s3: v('--series-3') || '#00b894',
        ink: v('--ink') || '#0f1b33', ink2: v('--ink-2') || '#64748b', grid: v('--grid') || '#eef1f6', surface: '#ffffff'
    };
    const nf = new Intl.NumberFormat('pt-BR');

    Chart.defaults.font.family = "Manrope, system-ui, sans-serif";
    Chart.defaults.font.size = 12;
    Chart.defaults.color = C.ink2;
    Chart.defaults.plugins.legend.display = false;
    Chart.defaults.animation.duration = 500;
    Object.assign(Chart.defaults.plugins.tooltip, {
        backgroundColor: '#0f1b33', titleColor: '#fff', bodyColor: '#dbe4f3', padding: 10, cornerRadius: 8,
        titleFont: { weight: '700' }, bodyFont: { weight: '500' }, displayColors: true, boxPadding: 4,
        callbacks: { label: ctx => ` ${ctx.dataset.label ? ctx.dataset.label + ': ' : ''}${nf.format(ctx.parsed.y ?? ctx.parsed.x ?? ctx.parsed)}` }
    });

    const axis = (extra = {}) => ({
        grid: { color: C.grid, drawTicks: false }, border: { display: false },
        ticks: { padding: 8, callback: function (val) { return typeof val === 'number' ? nf.format(val) : this.getLabelForValue(val); } },
        ...extra
    });
    const catAxis = (extra = {}) => ({ grid: { display: false }, border: { display: false }, ticks: { padding: 6, autoSkip: true, maxRotation: 0 }, ...extra });

    const bar = (id, labels, data, opt = {}) => {
        const el = document.getElementById(id);
        if (!el) return;
        const horizontal = opt.horizontal;
        new Chart(el, {
            type: 'bar',
            data: { labels, datasets: [{ label: opt.label || 'Chamados', data, backgroundColor: opt.color || C.s1, hoverBackgroundColor: opt.hover || '#1b64be',
                borderRadius: 4, borderSkipped: 'start', maxBarThickness: horizontal ? 18 : 34, categoryPercentage: 0.72, barPercentage: 0.9 }] },
            options: {
                maintainAspectRatio: false, indexAxis: horizontal ? 'y' : 'x',
                scales: horizontal
                    ? { x: axis({ beginAtZero: true }), y: catAxis({ ticks: { padding: 6, autoSkip: false, color: C.ink, callback: function (val) { const s = this.getLabelForValue(val); return s.length > 22 ? s.slice(0, 21) + '…' : s; } } }) }
                    : { y: axis({ beginAtZero: true }), x: catAxis() },
                plugins: { tooltip: { callbacks: { label: ctx => ` ${nf.format(horizontal ? ctx.parsed.x : ctx.parsed.y)} ${opt.unit || 'chamados'}` } } }
            }
        });
    };

    // Volume mensal
    bar('cMes', D.ChamadosMes.map(p => p.Rotulo), D.ChamadosMes.map(p => p.Valor));
    // Fluxo / categorias / autorização (horizontais)
    bar('cFluxo', D.PorFluxo.map(p => p.Rotulo.replace('_', ' ')), D.PorFluxo.map(p => p.Valor), { horizontal: true });
    bar('cCat', D.Categorias.map(p => p.Rotulo), D.Categorias.map(p => p.Valor), { horizontal: true });
    bar('cAut', D.DesviosAutorizacao.map(p => p.Rotulo.replace('_', ' ')), D.DesviosAutorizacao.map(p => p.Valor), { horizontal: true, unit: 'desvios' });

    // Ritmo diário (linha com área suave)
    const dia = document.getElementById('cDia');
    if (dia) {
        const ctx = dia.getContext('2d');
        const g = ctx.createLinearGradient(0, 0, 0, 260);
        g.addColorStop(0, 'rgba(37,125,224,.22)'); g.addColorStop(1, 'rgba(37,125,224,0)');
        const vals = D.ChamadosDia.map(p => p.Valor);
        const media = vals.length ? vals.reduce((a, b) => a + b, 0) / vals.length : 0;
        new Chart(dia, {
            type: 'line',
            data: { labels: D.ChamadosDia.map(p => p.Rotulo), datasets: [
                { label: 'Chamados', data: vals, borderColor: C.s1, backgroundColor: g, fill: true, cubicInterpolationMode: 'monotone', borderWidth: 2,
                  pointRadius: 0, pointHoverRadius: 5, pointHoverBackgroundColor: C.s1, pointHoverBorderColor: '#fff', pointHoverBorderWidth: 2 },
                { label: 'Média', data: vals.map(() => Math.round(media * 10) / 10), borderColor: C.ink2, borderDash: [4, 4], borderWidth: 1, pointRadius: 0, pointHoverRadius: 0, fill: false }
            ] },
            options: {
                maintainAspectRatio: false, interaction: { mode: 'index', intersect: false },
                scales: { y: axis({ beginAtZero: true }), x: catAxis({ ticks: { maxTicksLimit: 10, maxRotation: 0 } }) },
                plugins: { tooltip: { callbacks: { label: ctx => ` ${ctx.dataset.label}: ${nf.format(ctx.parsed.y)}` } } }
            }
        });
    }

    // Desvios por mês (empilhado)
    const dv = document.getElementById('cDesv');
    if (dv) {
        new Chart(dv, {
            type: 'bar',
            data: { labels: D.DesviosMesRotulos, datasets: [
                { label: 'Reprovação incorreta', data: D.DesviosMesReprovacao, backgroundColor: C.s1, borderRadius: 4, borderSkipped: 'start', maxBarThickness: 34, borderColor: '#fff', borderWidth: { top: 2 } },
                { label: 'Aprovação incorreta', data: D.DesviosMesAprovacao, backgroundColor: C.s2, borderRadius: 4, borderSkipped: 'start', maxBarThickness: 34, borderColor: '#fff', borderWidth: { top: 2 } }
            ] },
            options: {
                maintainAspectRatio: false, interaction: { mode: 'index', intersect: false },
                scales: { x: catAxis({ stacked: true }), y: axis({ stacked: true, beginAtZero: true }) },
                plugins: { tooltip: { callbacks: {
                    label: ctx => ` ${ctx.dataset.label}: ${nf.format(ctx.parsed.y)}`,
                    footer: items => 'Total: ' + nf.format(items.reduce((a, i) => a + i.parsed.y, 0))
                } } }
            }
        });
    }

    // Sparkline do KPI principal
    const sp = document.getElementById('spark');
    if (sp && D.ChamadosDia.length > 1) {
        new Chart(sp, {
            type: 'line',
            data: { labels: D.ChamadosDia.map(p => p.Rotulo), datasets: [{ data: D.ChamadosDia.map(p => p.Valor), borderColor: '#7cc0ff', borderWidth: 2, cubicInterpolationMode: 'monotone', pointRadius: 0, fill: false }] },
            options: { maintainAspectRatio: false, events: [], scales: { x: { display: false }, y: { display: false, beginAtZero: true } }, plugins: { tooltip: { enabled: false } } }
        });
    }
})();
