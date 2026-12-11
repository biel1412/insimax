// Máscaras e atalhos de formulário do InsiMAX
(function () {
    const onlyDigits = s => (s || '').replace(/\D/g, '');

    function maskDoc(v) {
        const d = onlyDigits(v).slice(0, 14);
        if (d.length <= 11) {
            return d.replace(/(\d{3})(\d)/, '$1.$2').replace(/(\d{3})(\d)/, '$1.$2').replace(/(\d{3})(\d{1,2})$/, '$1-$2');
        }
        return d.replace(/^(\d{2})(\d)/, '$1.$2').replace(/^(\d{2})\.(\d{3})(\d)/, '$1.$2.$3')
            .replace(/\.(\d{3})(\d)/, '.$1/$2').replace(/(\d{4})(\d)/, '$1-$2');
    }

    function maskCoop(v) {
        const raw = (v || '').replace(/[^\d_]/g, '');
        if (raw.includes('_')) return raw.slice(0, 7);
        const d = onlyDigits(raw).slice(0, 6);
        return d.length > 4 ? d.slice(0, 4) + '_' + d.slice(4) : d;
    }

    document.querySelectorAll('[data-doc]').forEach(el => el.addEventListener('input', () => { el.value = maskDoc(el.value); }));
    document.querySelectorAll('[data-coop]').forEach(el => el.addEventListener('input', () => { el.value = maskCoop(el.value); }));
    document.querySelectorAll('[data-upper]').forEach(el => el.addEventListener('input', () => {
        const p = el.selectionStart; el.value = el.value.toUpperCase(); el.setSelectionRange(p, p);
    }));

    // Ctrl+Enter = "Salvar e registrar outro"
    document.addEventListener('keydown', e => {
        if ((e.ctrlKey || e.metaKey) && e.key === 'Enter') {
            const b = document.querySelector('button[name="acao"][value="novo"]') || document.querySelector('form.form button[type="submit"]');
            if (b) { e.preventDefault(); b.click(); }
        }
    });

    // Toast some sozinho
    const t = document.querySelector('.toast');
    if (t) setTimeout(() => t.classList.add('hide'), 5000);
})();
