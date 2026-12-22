/* The shared account selector calls this whenever the role changes. */
(function () {
  function create(root) {
    return {
      setRole(role) { root.dataset.room = role; }
    };
  }
  (window.NX = window.NX || {}).RegisterScene = { create };
})();
