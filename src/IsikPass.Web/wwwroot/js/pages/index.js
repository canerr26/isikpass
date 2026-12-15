// Start page: send the user to the right screen.
(async () => {
  try {
    const me = await Api.me();
    location.replace(me.role === "EventManager" ? "gate.html" : "events.html");
  } catch (e) {
    location.replace("login.html");
  }
})();
