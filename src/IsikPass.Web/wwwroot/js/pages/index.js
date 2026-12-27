// Start page: send the user to their home screen, or to login.
(async () => {
  try {
    const me = await Api.me();
    location.replace(UI.homeFor(me.role));
  } catch {
    location.replace("login.html");
  }
})();
