// Order form helper: filter plans by service, fill the address, and preview the deposit.
// The server recalculates everything; this is only a preview. Keep the discount ladder
// in step with AdminOrderIds.Deposit in C#.
(function () {
  var customer = document.getElementById('customerSelect');
  var type = document.getElementById('typeSelect');
  var plan = document.getElementById('planSelect');
  var count = document.getElementById('connections');
  var address = document.getElementById('address');
  if (!customer || !type || !plan || !count) return;

  var each = document.getElementById('dep-each');
  var gross = document.getElementById('dep-gross');
  var pct = document.getElementById('dep-pct');
  var pay = document.getElementById('dep-pay');
  var note = document.getElementById('dep-note');

  function money(v) { return '$' + v.toFixed(2).replace(/\B(?=(\d{3})+(?!\d))/g, ','); }

  function discount(n, corporate) {
    if (!corporate) return 0;
    if (n > 50) return 100;
    if (n >= 25) return 75;
    if (n >= 15) return 50;
    if (n >= 10) return 25;
    return 0;
  }

  function filterPlans() {
    var t = type.value;
    Array.prototype.forEach.call(plan.options, function (o) {
      if (!o.value) return;
      var show = !t || o.getAttribute('data-type') === t;
      o.hidden = !show;
      o.disabled = !show;
    });
    var cur = plan.options[plan.selectedIndex];
    if (cur && cur.value && cur.disabled) plan.value = '';
  }

  function preview() {
    var p = plan.options[plan.selectedIndex];
    var c = customer.options[customer.selectedIndex];
    var n = parseInt(count.value, 10);
    if (!p || !p.value || !c || !c.value || !(n >= 1)) {
      each.textContent = gross.textContent = pct.textContent = pay.textContent = '-';
      note.textContent = 'Choose a customer and a plan to see the deposit.';
      return;
    }
    var typeOpt = type.querySelector('option[value="' + p.getAttribute('data-type') + '"]');
    var per = typeOpt ? parseFloat(typeOpt.getAttribute('data-deposit')) : NaN;
    if (isNaN(per)) return;
    var corporate = c.getAttribute('data-corporate') === '1';
    var d = discount(n, corporate);
    var total = per * n;
    each.textContent = money(per);
    gross.textContent = money(total);
    pct.textContent = d + '%';
    pay.textContent = money(Math.round(total * (100 - d)) / 100);
    note.textContent = corporate
      ? 'Corporate customer: bulk discount applies from 10 connections.'
      : 'Individual customer: no bulk discount.';
  }

  type.addEventListener('change', function () { filterPlans(); preview(); });
  plan.addEventListener('change', function () {
    var p = plan.options[plan.selectedIndex];
    if (p && p.value && type.value !== p.getAttribute('data-type')) {
      type.value = p.getAttribute('data-type');
      filterPlans();
    }
    preview();
  });
  customer.addEventListener('change', function () {
    var c = customer.options[customer.selectedIndex];
    if (address && c && c.value && !address.value.trim()) address.value = c.getAttribute('data-address') || '';
    preview();
  });
  count.addEventListener('input', preview);

  filterPlans();
  preview();
})();
