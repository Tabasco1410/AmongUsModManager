(function () {
  const api = window.AummSupport;
  const auth = api.auth;
  const db = api.db;
  const loginPanel = document.getElementById("login-panel");
  const dashboard = document.getElementById("dashboard");
  const list = document.getElementById("ticket-list");
  const threadPanel = document.getElementById("thread-panel");
  const threadEmpty = document.getElementById("thread-empty");
  const provider = new firebase.auth.GithubAuthProvider();
  let selectedTicketId = null;
  let currentTickets = [];
  let unsubscribeTickets = null;
  let unsubscribeMessages = null;
  let messageWatchVersion = 0;

  function element(tag, className, text) {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined) node.textContent = text;
    return node;
  }

  function renderMessages(messages) {
    const container = document.getElementById("thread-messages");
    container.replaceChildren();
    for (const message of messages || []) {
      const item = element("article", `admin-message ${message.sender === "admin" ? "admin" : "user"}`);
      item.append(element("small", "", `${message.sender === "admin" ? "管理者" : "利用者"} · ${message.createdAt ? new Date(message.createdAt).toLocaleString() : ""}`));
      item.append(element("div", "", message.body));
      container.append(item);
    }
    container.scrollTop = container.scrollHeight;
  }

  function renderTicketList(items) {
    list.replaceChildren();
    if (!items.length) {
      list.append(element("div", "admin-note", "問い合わせはありません。"));
      return;
    }
    for (const ticket of items) {
      const button = element("button", `admin-ticket${ticket.id === selectedTicketId ? " active" : ""}`);
      button.type = "button";
      button.append(element("strong", "", ticket.subject));
      button.append(element("small", "", `${ticket.category} · ${ticket.id} · ${ticket.lastSender === "user" ? "未返信" : "返信済み"}`));
      button.addEventListener("click", () => openTicket(ticket));
      list.append(button);
    }
  }

  function openTicket(ticket) {
    selectedTicketId = ticket.id;
    document.getElementById("reply-error").textContent = "";
    document.getElementById("thread-title").textContent = ticket.subject;
    document.getElementById("thread-meta").textContent =
      `${ticket.category} · ${ticket.id} · ${ticket.status}`;
    threadEmpty.classList.add("admin-hidden");
    threadPanel.classList.remove("admin-hidden");
    renderTicketList(currentTickets);

    if (unsubscribeMessages) unsubscribeMessages();
    const version = ++messageWatchVersion;
    unsubscribeMessages = db.collection("supportTickets").doc(ticket.id).collection("messages")
      .orderBy("createdAt", "asc")
      .limitToLast(200)
      .onSnapshot(snapshot => {
        if (version === messageWatchVersion) {
          renderMessages(snapshot.docs.map(document => ({
            id: document.id,
            sender: document.get("sender") || "user",
            body: document.get("body") || "",
            createdAt: document.get("createdAt")?.toDate?.().toISOString() || ""
          })));
        }
      }, error => {
        if (version === messageWatchVersion)
          document.getElementById("reply-error").textContent = error.message;
      });
  }

  function listenToTickets() {
    if (unsubscribeTickets) unsubscribeTickets();
    unsubscribeTickets = db.collection("supportTickets")
      .orderBy("updatedAt", "desc")
      .limit(100)
      .onSnapshot(snapshot => {
        currentTickets = snapshot.docs.map(document => ({
          id: document.id,
          category: document.get("category") || "other",
          subject: document.get("subject") || "",
          status: document.get("status") || "open",
          lastSender: document.get("lastSender") || "user",
          ownerUid: document.get("ownerUid") || ""
        }));
        renderTicketList(currentTickets);
        const selected = currentTickets.find(ticket => ticket.id === selectedTicketId);
        if (selected) {
          document.getElementById("thread-title").textContent = selected.subject;
          document.getElementById("thread-meta").textContent =
            `${selected.category} · ${selected.id} · ${selected.status}`;
        } else if (selectedTicketId) {
          selectedTicketId = null;
          if (unsubscribeMessages) unsubscribeMessages();
          unsubscribeMessages = null;
          threadPanel.classList.add("admin-hidden");
          threadEmpty.classList.remove("admin-hidden");
        }
      }, error => {
        list.replaceChildren(element("div", "admin-error", error.message));
      });
  }

  async function refreshTickets() {
    try {
      const snapshot = await db.collection("supportTickets")
        .orderBy("updatedAt", "desc")
        .limit(100)
        .get();
      currentTickets = snapshot.docs.map(document => ({
        id: document.id,
        category: document.get("category") || "other",
        subject: document.get("subject") || "",
        status: document.get("status") || "open",
        lastSender: document.get("lastSender") || "user",
        ownerUid: document.get("ownerUid") || ""
      }));
      renderTicketList(currentTickets);
    } catch (error) {
      list.replaceChildren(element("div", "admin-error", error.message));
    }
  }

  document.getElementById("login-button").addEventListener("click", async () => {
    document.getElementById("login-error").textContent = "";
    try {
      await auth.signInWithPopup(provider);
    } catch (error) {
      document.getElementById("login-error").textContent = error.message;
    }
  });
  document.getElementById("logout-button").addEventListener("click", () => auth.signOut());
  document.getElementById("refresh-button").addEventListener("click", refreshTickets);
  document.getElementById("reply-form").addEventListener("submit", async event => {
    event.preventDefault();
    if (!selectedTicketId) return;
    const button = event.currentTarget.querySelector('button[type="submit"]');
    const error = document.getElementById("reply-error");
    error.textContent = "";
    button.disabled = true;
    try {
      const ticket = currentTickets.find(item => item.id === selectedTicketId);
      if (!ticket) throw new Error("問い合わせ情報を読み込めません。");
      await api.reply(
        selectedTicketId,
        document.getElementById("reply-message").value,
        "admin",
        ticket.ownerUid
      );
      document.getElementById("reply-message").value = "";
    } catch (cause) {
      error.textContent = cause.message;
    } finally {
      button.disabled = false;
    }
  });

  auth.onAuthStateChanged(async user => {
    if (user && !api.isSupportAdmin(user)) {
      document.getElementById("login-error").textContent =
        "このページはTabasco1410のGitHubアカウントのみ利用できます。";
      await auth.signOut();
      return;
    }

    loginPanel.classList.toggle("admin-hidden", Boolean(user));
    dashboard.classList.toggle("admin-hidden", !user);
    if (!user) {
      if (unsubscribeTickets) unsubscribeTickets();
      if (unsubscribeMessages) unsubscribeMessages();
      unsubscribeTickets = null;
      unsubscribeMessages = null;
      selectedTicketId = null;
      currentTickets = [];
      list.replaceChildren();
      threadPanel.classList.add("admin-hidden");
      threadEmpty.classList.remove("admin-hidden");
      return;
    }

    const githubAccount = user.providerData.find(item => item.providerId === "github.com");
    document.getElementById("admin-account").textContent =
      githubAccount?.displayName || user.email || "Tabasco1410";
    listenToTickets();
  });

  window.addEventListener("pagehide", () => {
    if (unsubscribeTickets) unsubscribeTickets();
    if (unsubscribeMessages) unsubscribeMessages();
  });
})();
