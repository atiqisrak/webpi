(function () {
  'use strict';
  var reduce = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  var $ = function (s, r) { return (r || document).querySelector(s); };
  var $$ = function (s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); };

  /* hero entrance */
  requestAnimationFrame(function () { requestAnimationFrame(function () { document.body.classList.add('loaded'); }); });

  /* sticky nav shadow + mobile menu */
  var nav = $('#nav'), btn = $('#menuBtn');
  function onScroll() { nav.classList.toggle('stuck', window.scrollY > 10); }
  onScroll(); window.addEventListener('scroll', onScroll, { passive: true });
  function setMenu(open) { nav.classList.toggle('menu-open', open); btn.setAttribute('aria-expanded', open); }
  btn.addEventListener('click', function () { setMenu(!nav.classList.contains('menu-open')); });
  $$('#links a').forEach(function (a) { a.addEventListener('click', function () { setMenu(false); }); });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape') setMenu(false); });

  /* scale the fixed 1200x470 hero collage to the available width */
  var box = $('#stageBox');
  function fit() { box.style.setProperty('--s', Math.min(1, box.clientWidth / 1200)); }
  fit(); window.addEventListener('resize', fit);

  /* scroll reveal + triggers for bars, terminal, etc. */
  var targets = $$('.reveal, .bars, .limit, .mini, .term, .browser, .checks');
  function show(el) {
    el.classList.add('in');
    if (el.querySelector && el.querySelector('[data-count]')) countUp(el);
  }
  function countUp(el) { /* "0 bytes" ticks in from a noisy value so it reads as a live counter */
    var n = $('[data-count]', el); if (!n || n._done || reduce) return; n._done = true;
    var steps = [48213, 9021, 1204, 77, 3, 0], i = 0;
    var t = setInterval(function () { n.textContent = steps[i].toLocaleString('en-US'); if (++i >= steps.length) clearInterval(t); }, 110);
  }
  if ('IntersectionObserver' in window) {
    var io = new IntersectionObserver(function (es) {
      es.forEach(function (e) { if (e.isIntersecting) { show(e.target); io.unobserve(e.target); } });
    }, { threshold: 0.18, rootMargin: '0px 0px -40px 0px' });
    targets.forEach(function (t) { io.observe(t); });
  } else { targets.forEach(show); }

  /* before/after compare slider (pointer drag + keyboard via the range input) */
  var cmp = $('#compare'), range = $('input', cmp), auto = true, started = false;
  function setPos(v) { cmp.style.setProperty('--p', v + '%'); range.value = v; }
  range.addEventListener('input', function () { auto = false; setPos(range.value); });
  ['pointerdown'].forEach(function (ev) { cmp.addEventListener(ev, function () { auto = false; cmp.classList.add('drag'); }); });
  ['pointerup', 'pointercancel', 'pointerleave'].forEach(function (ev) { cmp.addEventListener(ev, function () { cmp.classList.remove('drag'); }); });
  /* one gentle demo sweep the first time it scrolls into view */
  if (!reduce && 'IntersectionObserver' in window) {
    var demo = new IntersectionObserver(function (es) {
      if (!es[0].isIntersecting || started) return; started = true; demo.disconnect();
      var t0 = null, dur = 2600;
      (function step(t) {
        if (!auto) return; if (!t0) t0 = t;
        var k = Math.min(1, (t - t0) / dur);
        setPos(50 + Math.sin(k * Math.PI * 2) * 30 * (1 - k * .3));
        if (k < 1) requestAnimationFrame(step); else setPos(50);
      })(performance.now());
    }, { threshold: 0.6 });
    demo.observe(cmp);
  }

  /* FAQ: close the others so the grid stays tidy */
  var det = $$('#faq details');
  det.forEach(function (d) { d.addEventListener('toggle', function () { if (d.open) det.forEach(function (o) { if (o !== d) o.open = false; }); }); });
})();
