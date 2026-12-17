// StockBridge - script dùng chung
(function () {
    // Nút "lên đầu trang"
    const toTop = document.getElementById('backToTop');
    if (toTop) {
        window.addEventListener('scroll', () => { toTop.style.display = window.scrollY > 400 ? 'block' : 'none'; });
        toTop.addEventListener('click', () => window.scrollTo({ top: 0, behavior: 'smooth' }));
    }

    const vnd = n => new Intl.NumberFormat('vi-VN').format(Math.round(n)) + ' đ';

    // Trang chi tiết lô: tạm tính tiền khi đổi số lượng
    const qty = document.getElementById('buyQty');
    const total = document.getElementById('buyTotal');
    const deposit = document.getElementById('buyDeposit');
    if (qty && total) {
        const price = Number(qty.dataset.price);
        const update = () => {
            const t = price * Number(qty.value || 0);
            total.textContent = vnd(t);
            if (deposit) deposit.textContent = vnd(t * 0.3);
        };
        qty.addEventListener('input', update);
        update();
    }

    // Phóng to ảnh lô hàng
    const zoomModal = document.getElementById('zoomModal');
    if (zoomModal) {
        const modal = new bootstrap.Modal(zoomModal);
        document.querySelectorAll('img.zoomable').forEach(img => img.addEventListener('click', () => {
            document.getElementById('zoomImg').src = img.src;
            modal.show();
        }));
        zoomModal.addEventListener('click', () => modal.hide());
    }

    // Form đăng lô: xem trước ảnh và tô sáng bước đang nhập
    const imageInput = document.getElementById('imageInput');
    const preview = document.getElementById('imagePreview');
    if (imageInput && preview) {
        imageInput.addEventListener('change', () => {
            preview.innerHTML = '';
            [...imageInput.files].forEach(f => {
                const img = document.createElement('img');
                img.src = URL.createObjectURL(f);
                img.className = 'rounded border';
                img.width = 90; img.height = 68; img.style.objectFit = 'cover';
                preview.appendChild(img);
            });
        });
    }
    const steps = document.querySelectorAll('.stepper .step');
    if (steps.length) {
        const sections = document.querySelectorAll('.form-step');
        const activate = n => steps.forEach(s => s.classList.toggle('active', Number(s.dataset.step) <= n));
        sections.forEach(sec => {
            sec.addEventListener('focusin', () => activate(Number(sec.dataset.step)));
        });
        steps.forEach(s => s.addEventListener('click', () => {
            document.querySelector(`.form-step[data-step="${s.dataset.step}"]`)?.scrollIntoView({ behavior: 'smooth', block: 'start' });
        }));
    }
    // Thư viện ảnh: bấm ảnh nhỏ để đổi ảnh lớn
    const main = document.getElementById('galleryMain');
    document.querySelectorAll('[data-gallery-thumb]').forEach(t => {
        const show = () => {
            main.src = t.src;
            document.querySelectorAll('[data-gallery-thumb]').forEach(x => x.classList.toggle('active', x === t));
        };
        t.addEventListener('click', show);
        t.addEventListener('mouseenter', show);
    });

    // Nút tăng/giảm số lượng
    document.querySelectorAll('.sb-qty').forEach(box => {
        const input = box.querySelector('input');
        const step = Number(box.dataset.step || 1);
        box.querySelectorAll('[data-qty]').forEach(b => b.addEventListener('click', () => {
            const min = Number(input.min || 1), max = Number(input.max || Infinity);
            let v = Number(input.value || min) + (b.dataset.qty === '+' ? step : -step);
            input.value = Math.min(max, Math.max(min, v));
            input.dispatchEvent(new Event('input'));
        }));
    });

    // Đồng hồ đếm ngược "Lô xả kho" – làm mới lúc 0 giờ mỗi ngày
    const cd = document.querySelector('[data-countdown]');
    if (cd) {
        const pad = n => String(n).padStart(2, '0');
        const tick = () => {
            const now = new Date(), end = new Date(now);
            end.setHours(24, 0, 0, 0);
            const s = Math.max(0, Math.floor((end - now) / 1000));
            cd.querySelector('[data-h]').textContent = pad(Math.floor(s / 3600));
            cd.querySelector('[data-m]').textContent = pad(Math.floor(s % 3600 / 60));
            cd.querySelector('[data-s]').textContent = pad(s % 60);
        };
        tick();
        setInterval(tick, 1000);
    }
    // Chuông thông báo: đếm số chưa đọc, tải danh sách khi mở, đánh dấu đã đọc
    const bell = document.getElementById('notifBell');
    if (bell) {
        const badges = document.querySelectorAll('.js-notif-count');
        const setCount = n => badges.forEach(b => { b.hidden = !n; b.textContent = n > 9 ? '9+' : n; });
        const refresh = () => fetch('/Notifications/Count', { headers: { 'X-Requested-With': 'fetch' } })
            .then(r => r.ok ? r.json() : { count: 0 }).then(d => setCount(d.count)).catch(() => { });
        refresh();
        setInterval(refresh, 60000);
        const list = document.getElementById('notifList');
        const token = bell.querySelector('input[name="__RequestVerificationToken"]')?.value;
        bell.addEventListener('show.bs.dropdown', () => {
            fetch('/Notifications/Dropdown').then(r => r.text()).then(html => {
                list.innerHTML = html;
                return fetch('/Notifications/MarkRead', { method: 'POST', headers: { 'RequestVerificationToken': token || '' } });
            }).then(() => setCount(0)).catch(() => { });
        });
    }

    const tokenOf = root => root?.querySelector('input[name="__RequestVerificationToken"]')?.value || '';

    // Nút sao chép (số tài khoản, số tiền, nội dung chuyển khoản)
    document.querySelectorAll('[data-copy]').forEach(b => b.addEventListener('click', async () => {
        const old = b.innerHTML;
        try { await navigator.clipboard.writeText(b.dataset.copy); b.innerHTML = '<i class="bi bi-check2"></i> Đã chép'; }
        catch { b.innerHTML = 'Hãy chép thủ công'; }
        setTimeout(() => b.innerHTML = old, 1500);
    }));

    // Số cuộc trò chuyện chưa đọc trên header
    const chatBadges = document.querySelectorAll('.js-chat-count');
    if (chatBadges.length) {
        const setChat = n => chatBadges.forEach(b => { b.hidden = !n; b.textContent = n > 9 ? '9+' : n; });
        const refreshChat = () => fetch('/Chat/Unread').then(r => r.ok && r.headers.get('content-type')?.includes('json') ? r.json() : { count: 0 })
            .then(d => setChat(d.count)).catch(() => { });
        refreshChat();
        setInterval(refreshChat, 30000);
    }

    // Trang Tin nhắn: tải tin mới mỗi 5 giây, gửi tin bằng fetch (kèm antiforgery token)
    const chatBody = document.getElementById('chatBody');
    if (chatBody) {
        const id = chatBody.dataset.thread;
        const form = document.getElementById('chatForm');
        const input = document.getElementById('chatText');
        const warn = document.getElementById('chatWarn');
        let last = 0, busy = false;
        const add = m => {
            if (m.id <= last) return;
            last = m.id;
            const row = document.createElement('div');
            row.className = 'msg ' + (m.mine ? 'mine' : 'theirs') + (m.masked ? ' masked' : '');
            const bubble = document.createElement('div');
            bubble.className = 'bubble';
            bubble.textContent = m.body;                       // textContent: chống XSS
            const at = document.createElement('div');
            at.className = 'at';
            at.textContent = m.at + (m.masked ? ' · đã ẩn thông tin liên hệ' : '');
            row.append(bubble, at);
            chatBody.appendChild(row);
        };
        const load = () => {
            if (busy || document.hidden) return;
            busy = true;
            const nearBottom = chatBody.scrollHeight - chatBody.scrollTop - chatBody.clientHeight < 80;
            fetch(`/Chat/Messages/${id}?after=${last}`).then(r => r.json()).then(d => {
                const before = last;
                d.messages.forEach(add);
                if (!before && !d.messages.length) chatBody.innerHTML = '<div class="text-center text-muted small py-4 js-empty">Hãy gửi lời chào để bắt đầu trao đổi về lô hàng.</div>';
                if (d.messages.length) { chatBody.querySelector('.js-empty')?.remove(); if (nearBottom || !before) chatBody.scrollTop = chatBody.scrollHeight; }
            }).catch(() => { }).finally(() => busy = false);
        };
        load();
        setInterval(load, 5000);
        form.addEventListener('submit', e => {
            e.preventDefault();
            const body = input.value.trim();
            if (!body) return;
            input.value = '';
            const fd = new FormData();
            fd.append('body', body);
            fetch(`/Chat/Send/${id}`, { method: 'POST', body: fd, headers: { 'RequestVerificationToken': tokenOf(form) } })
                .then(r => r.json()).then(d => {
                    if (d.message) { chatBody.querySelector('.js-empty')?.remove(); add(d.message); chatBody.scrollTop = chatBody.scrollHeight; }
                    warn.hidden = !d.warning && !d.error;
                    warn.textContent = d.warning || d.error || '';
                }).catch(() => { input.value = body; });
        });
    }

    // Trợ lý StockAI
    const ai = document.getElementById('stockai');
    if (ai) {
        const panel = document.getElementById('stockaiPanel');
        const toggle = document.getElementById('stockaiToggle');
        const body = document.getElementById('stockaiBody');
        const chips = document.getElementById('stockaiChips');
        const form = document.getElementById('stockaiForm');
        const input = document.getElementById('stockaiText');
        const say = (text, who) => {
            const d = document.createElement('div');
            d.className = 'ai-msg ' + who;
            d.textContent = text;
            body.appendChild(d);
            body.scrollTop = body.scrollHeight;
            return d;
        };
        const renderChips = list => {
            chips.innerHTML = '';
            (list || []).forEach(c => {
                const b = document.createElement('button');
                b.type = 'button'; b.textContent = c;
                b.addEventListener('click', () => ask(c));
                chips.appendChild(b);
            });
        };
        const renderLots = lots => {
            if (!lots || !lots.length) return;
            const wrap = document.createElement('div');
            wrap.className = 'ai-lots';
            lots.forEach(l => {
                const a = document.createElement('a');
                a.href = l.url; a.className = 'ai-lot';
                const img = document.createElement('img'); img.src = l.image; img.alt = '';
                const t = document.createElement('div');
                const strong = document.createElement('strong'); strong.textContent = l.title;
                const small = document.createElement('small'); small.textContent = l.price;
                t.append(strong, small);
                a.append(img, t);
                wrap.appendChild(a);
            });
            body.appendChild(wrap);
            body.scrollTop = body.scrollHeight;
        };
        const ask = q => {
            q = (q || '').trim();
            if (!q) return;
            say(q, 'me');
            const typing = say('', 'bot typing');
            typing.innerHTML = '<span></span><span></span><span></span>';
            const fd = new FormData(); fd.append('message', q);
            fetch('/StockAI/Ask', { method: 'POST', body: fd, headers: { 'RequestVerificationToken': tokenOf(form) } })
                .then(r => r.json())
                .then(d => new Promise(res => setTimeout(() => res(d), 450)))
                .then(d => { typing.remove(); say(d.text, 'bot'); renderLots(d.lots); renderChips(d.chips); })
                .catch(() => { typing.remove(); say('Xin lỗi, StockAI đang bận. Bạn thử lại sau nhé.', 'bot'); });
        };
        let greeted = false;
        const open = show => {
            panel.hidden = !show;
            toggle.setAttribute('aria-expanded', show);
            ai.classList.toggle('open', show);
            if (show && !greeted) {
                greeted = true;
                say('Xin chào! Mình là StockAI 🤖 Mình có thể hướng dẫn cách mua hàng, chuyển cọc, quy trình, phí sàn, hoặc tìm lô hàng giúp bạn.', 'bot');
                renderChips(['Cách mua hàng', 'Thông tin chuyển cọc', 'Quy trình giao dịch', 'Phí sàn', 'Tìm giấy A4', 'Tìm thùng carton']);
            }
            if (show) setTimeout(() => input.focus(), 50);
        };
        toggle.addEventListener('click', () => open(panel.hidden));
        document.getElementById('stockaiClose').addEventListener('click', () => open(false));
        document.querySelectorAll('[data-stockai-open]').forEach(a => a.addEventListener('click', e => { e.preventDefault(); open(true); }));
        form.addEventListener('submit', e => { e.preventDefault(); const q = input.value; input.value = ''; ask(q); });
        document.addEventListener('keydown', e => { if (e.key === 'Escape' && !panel.hidden) open(false); });
    }

    // Popup ưu đãi trang chủ: hiện 1 lần mỗi phiên trình duyệt
    const sale = document.getElementById('salePopup');
    if (sale && !sessionStorage.getItem('sb_sale_seen')) {
        const m = new bootstrap.Modal(sale);
        setTimeout(() => { m.show(); sessionStorage.setItem('sb_sale_seen', '1'); }, 900);
    }

    // Tết: cánh hoa mai rơi nhẹ (tắt nếu người dùng giảm chuyển động)
    const petals = document.querySelector('.tet-petals');
    if (petals && !window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
        const n = window.innerWidth < 768 ? 6 : 12;
        for (let i = 0; i < n; i++) {
            const p = document.createElement('i');
            p.style.left = (Math.random() * 100) + 'vw';
            p.style.animationDelay = (Math.random() * 12) + 's';
            p.style.animationDuration = (10 + Math.random() * 8) + 's';
            p.style.setProperty('--drift', (Math.random() * 120 - 60) + 'px');
            p.style.setProperty('--size', (10 + Math.random() * 8) + 'px');
            if (i % 3 === 0) p.className = 'peach';
            petals.appendChild(p);
        }
        document.addEventListener('visibilitychange', () => petals.classList.toggle('paused', document.hidden));
    }
})();
