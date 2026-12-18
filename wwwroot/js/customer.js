// Mobile sidebar: open with the burger, close with the scrim or Escape.
(function () {
  var body = document.body;
  var toggle = document.querySelector('[data-nx-toggle]');
  var scrim = document.querySelector('[data-nx-close]');

  function setOpen(open) {
    body.classList.toggle('nx-sidebar-open', open);
    if (toggle) toggle.setAttribute('aria-expanded', String(open));
  }

  if (toggle) toggle.addEventListener('click', function () {
    setOpen(!body.classList.contains('nx-sidebar-open'));
  });
  if (scrim) scrim.addEventListener('click', function () { setOpen(false); });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape') setOpen(false); });
})();
