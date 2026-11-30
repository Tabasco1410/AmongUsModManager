(function () {
  const api = window.AummSupport;
  let tickets = [];
  let selectedTicket = null;
  let unsubscribeTickets = null;
  let unsubscribeMessages = null;
  let messageWatchVersion = 0;
  const list = document.getElementById("ticket-list");
  const emptyState = document.getElementById("empty-state");
  const threadPanel = document.getElementById("thread-panel");
  const labels = { bug: "不具合", question: "質問", feature: "機能要望", other: "その他" };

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
      const item = element("article", `support-message ${message.sender === "admin" ? "admin" : "user"}`);
      item.append(element("small", "", `${message.sender === "admin" ? "管理者" : "あなた"} · ${message.createdAt ? new Date(message.createdAt).toLocaleString() : ""}`));
      item.append(element("div", "", message.body));
      container.append(item);
    }
    container.scrollTop = container.scrollHeight;
  }

  function renderTicketList() {
    list.replaceChildren();
    emptyState.classList.toggle("support-hidden", tickets.length > 0);
    tickets.forEach(ticket => {
      const button = element("button", `support-ticket${selectedTicket?.ticketId === ticket.ticketId ? " active" : ""}`);
      button.type = "button";
      button.append(element("strong", "", ticket.subject || ticket.ticketId));
      button.append(element("small", "", `${labels[ticket.category] || "お問い合わせ"} · ${ticket.ticketId.slice(0, 10)}…`));
      button.addEventListener("click", () => openTicket(ticket));
      list.append(button);
    });
  }

  function openTicket(ticket) {
    selectedTicket = ticket;
    document.getElementById("reply-error").textContent = "";
    document.getElementById("thread-title").textContent =
      `${labels[ticket.category] || "お問い合わせ"} · ${ticket.subject}`;
    threadPanel.classList.remove("support-hidden");
    renderTicketList();

    if (unsubscribeMessages) unsubscribeMessages();
    document.getElementById("thread-messages").replaceChildren();
    const version = ++messageWatchVersion;
    api.watchMessages(ticket.ticketId, renderMessages, error => {
      if (version === messageWatchVersion) {
        document.getElementById("thread-messages").replaceChildren(
          element("div", "support-error", error.message)
        );
      }
    }).then(unsubscribe => {
      if (version === messageWatchVersion) unsubscribeMessages = unsubscribe;
      else unsubscribe();
    }).catch(error => {
      if (version === messageWatchVersion) {
        document.getElementById("thread-messages").replaceChildren(
          element("div", "support-error", error.message)
        );
      }
    });
  }

  document.getElementById("create-form").addEventListener("submit", async event => {
    event.preventDefault();
    const error = document.getElementById("create-error");
    const status = document.getElementById("create-status");
    const button = event.currentTarget.querySelector('button[type="submit"]');
    error.textContent = "";
    status.textContent = "";
    button.disabled = true;
    try {
      const ticket = await api.createTicket({
        source: "website",
        category: document.getElementById("category").value,
        subject: document.getElementById("subject").value,
        message: document.getElementById("message").value
      });
      event.currentTarget.reset();
      status.textContent = `送信しました。問い合わせID: ${ticket.ticketId}`;
      openTicket(ticket);
    } catch (cause) {
      error.textContent = cause.message || "送信できませんでした。時間をおいて再度お試しください。";
    } finally {
      button.disabled = false;
    }
  });

  document.getElementById("reply-form").addEventListener("submit", async event => {
    event.preventDefault();
    if (!selectedTicket) return;
    const error = document.getElementById("reply-error");
    const button = event.currentTarget.querySelector('button[type="submit"]');
    error.textContent = "";
    button.disabled = true;
    try {
      await api.reply(selectedTicket.ticketId, document.getElementById("reply-message").value);
      document.getElementById("reply-message").value = "";
    } catch (cause) {
      error.textContent = cause.message || "返信を送信できませんでした。";
    } finally {
      button.disabled = false;
    }
  });

  api.watchTickets(items => {
    tickets = items;
    if (selectedTicket) {
      selectedTicket = tickets.find(ticket => ticket.ticketId === selectedTicket.ticketId) || null;
      if (!selectedTicket) {
        if (unsubscribeMessages) unsubscribeMessages();
        unsubscribeMessages = null;
        threadPanel.classList.add("support-hidden");
      } else {
        document.getElementById("thread-title").textContent =
          `${labels[selectedTicket.category] || "お問い合わせ"} · ${selectedTicket.subject}`;
      }
    }
    renderTicketList();
    if (!selectedTicket && tickets.length > 0) openTicket(tickets[0]);
  }, error => {
    document.getElementById("create-error").textContent = error.message;
  }).then(unsubscribe => {
    unsubscribeTickets = unsubscribe;
  }).catch(error => {
    document.getElementById("create-error").textContent = error.message;
  });

  window.addEventListener("pagehide", () => {
    if (unsubscribeTickets) unsubscribeTickets();
    if (unsubscribeMessages) unsubscribeMessages();
  });
})();
