(function () {
  const legacyStorageKey = "aumm-support-tickets-v1";
  const adminGithubId = "159014196";

  if (!firebase.apps.length) {
    firebase.initializeApp(window.AUMM_FIREBASE_CONFIG);
  }
  const auth = firebase.auth();
  const db = firebase.firestore();
  let authReady;

  try {
    localStorage.removeItem(legacyStorageKey);
  } catch (error) {
    console.warn("Could not remove legacy support credentials from local storage.", error);
  }

  function ensureAuthenticated() {
    if (auth.currentUser) return Promise.resolve(auth.currentUser);
    if (!authReady) {
      authReady = new Promise((resolve, reject) => {
        let unsubscribe = () => {};
        unsubscribe = auth.onAuthStateChanged(async user => {
          unsubscribe();
          if (user) {
            resolve(user);
            return;
          }
          try {
            const result = await auth.signInAnonymously();
            resolve(result.user);
          } catch (error) {
            reject(error);
          }
        }, error => {
          unsubscribe();
          reject(error);
        });
      });
    }
    return authReady;
  }

  function isSupportAdmin(user) {
    return Boolean(user && (
      user.uid === `github.com:${adminGithubId}`
      || user.providerData.some(provider =>
        provider.providerId === "github.com" && provider.uid === adminGithubId
      )
    ));
  }

  function ticketFromDocument(document) {
    const data = document.data();
    return {
      id: document.id,
      ticketId: document.id,
      category: data.category || "other",
      subject: data.subject || "",
      status: data.status || "open",
      lastSender: data.lastSender || "user",
      createdAt: data.createdAt?.toDate?.().toISOString() || "",
      updatedAt: data.updatedAt?.toDate?.().toISOString() || ""
    };
  }

  function messageFromDocument(document) {
    const data = document.data();
    return {
      id: document.id,
      sender: data.sender || "user",
      body: data.body || "",
      createdAt: data.createdAt?.toDate?.().toISOString() || ""
    };
  }

  function newTicketId() {
    const bytes = new Uint8Array(20);
    crypto.getRandomValues(bytes);
    return Array.from(bytes, value => value.toString(16).padStart(2, "0")).join("");
  }

  async function watchTickets(onUpdate, onError) {
    const user = await ensureAuthenticated();
    return db.collection("supportTickets")
      .where("ownerUid", "==", user.uid)
      .orderBy("updatedAt", "desc")
      .limit(100)
      .onSnapshot(snapshot => onUpdate(snapshot.docs.map(ticketFromDocument)), onError);
  }

  async function watchMessages(ticketId, onUpdate, onError) {
    await ensureAuthenticated();
    return db.collection("supportTickets").doc(ticketId).collection("messages")
      .orderBy("createdAt", "asc")
      .limitToLast(200)
      .onSnapshot(snapshot => onUpdate(snapshot.docs.map(messageFromDocument)), onError);
  }

  async function createTicket({ category, subject, message, source = "website" }) {
    const user = await ensureAuthenticated();
    const cleanCategory = String(category || "").trim().toLowerCase();
    const cleanSubject = String(subject || "").trim();
    const cleanMessage = String(message || "").trim();
    if (!["bug", "question", "feature", "other"].includes(cleanCategory)
      || cleanSubject.length < 2 || cleanSubject.length > 120
      || cleanMessage.length < 10 || cleanMessage.length > 5000) {
      throw new Error("種類・件名・内容を確認してください。");
    }

    const ticketRef = db.collection("supportTickets").doc(newTicketId());
    const messageRef = ticketRef.collection("messages").doc("initial");
    const supportLimitRef = db.collection("supportLimits").doc(user.uid);
    const serverTimestamp = firebase.firestore.FieldValue.serverTimestamp();
    const batch = db.batch();
    batch.set(supportLimitRef, { lastTicketAt: serverTimestamp });
    batch.set(ticketRef, {
      ownerUid: user.uid,
      category: cleanCategory,
      subject: cleanSubject,
      status: "open",
      lastSender: "user",
      lastUserMessageAt: serverTimestamp,
      createdAt: serverTimestamp,
      updatedAt: serverTimestamp,
      appVersion: "",
      source: source === "app" ? "app" : "website"
    });
    batch.set(messageRef, {
      ownerUid: user.uid,
      sender: "user",
      body: cleanMessage,
      createdAt: serverTimestamp,
      discordNotified: false
    });
    await batch.commit();

    return {
      ticketId: ticketRef.id,
      id: ticketRef.id,
      category: cleanCategory,
      subject: cleanSubject,
      status: "open",
      lastSender: "user",
      createdAt: new Date().toISOString(),
      updatedAt: new Date().toISOString()
    };
  }

  async function reply(ticketId, message, sender = "user", ownerUid = null) {
    const user = await ensureAuthenticated();
    const body = String(message || "").trim();
    if (!body || body.length > 5000) {
      throw new Error("返信は1～5000文字で入力してください。");
    }
    if (sender !== "user" && sender !== "admin") {
      throw new Error("返信者の種類が正しくありません。");
    }
    if (sender === "admin" && typeof ownerUid !== "string") {
      throw new Error("問い合わせ所有者を確認できません。");
    }

    const ticketRef = db.collection("supportTickets").doc(ticketId);
    const messageRef = ticketRef.collection("messages").doc();
    const serverTimestamp = firebase.firestore.FieldValue.serverTimestamp();
    const updates = {
      lastSender: sender,
      updatedAt: serverTimestamp
    };
    if (sender === "user") updates.lastUserMessageAt = serverTimestamp;
    else updates.lastAdminMessageAt = serverTimestamp;

    const batch = db.batch();
    batch.update(ticketRef, updates);
    batch.set(messageRef, {
      ownerUid: sender === "admin" ? ownerUid : user.uid,
      sender,
      body,
      createdAt: serverTimestamp,
      discordNotified: false
    });
    await batch.commit();
  }

  window.AummSupport = {
    auth,
    db,
    ensureAuthenticated,
    isSupportAdmin,
    watchTickets,
    watchMessages,
    createTicket,
    reply
  };
})();
