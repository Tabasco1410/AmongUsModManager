import { applicationDefault, initializeApp } from "firebase-admin/app";
import { FieldValue, getFirestore } from "firebase-admin/firestore";

const projectId = "amongusmodmanager";
const batchLimit = 20;
const webhookUrl = process.env.DISCORD_WEBHOOK_URL;

if (!webhookUrl) {
  throw new Error("The DISCORD_WEBHOOK_URL secret is required.");
}

const parsedWebhookUrl = new URL(webhookUrl);
if (parsedWebhookUrl.protocol !== "https:"
  || !["discord.com", "discordapp.com"].includes(parsedWebhookUrl.hostname)
  || !parsedWebhookUrl.pathname.startsWith("/api/webhooks/")) {
  throw new Error("DISCORD_WEBHOOK_URL must be a Discord webhook URL.");
}

initializeApp({
  credential: applicationDefault(),
  projectId
});

const db = getFirestore();
const pendingMessages = await db.collectionGroup("messages")
  .where("sender", "==", "user")
  .where("discordNotified", "==", false)
  .orderBy("createdAt", "asc")
  .limit(batchLimit)
  .get();

for (const messageSnapshot of pendingMessages.docs) {
  const ticketReference = messageSnapshot.ref.parent.parent;
  if (!ticketReference) {
    throw new Error(`Could not resolve the ticket for message ${messageSnapshot.id}.`);
  }

  const ticketSnapshot = await ticketReference.get();
  if (!ticketSnapshot.exists) {
    throw new Error(`Support ticket ${ticketReference.id} was not found.`);
  }

  const ticket = ticketSnapshot.data();
  const response = await fetch(webhookUrl, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({
      allowed_mentions: { parse: [] },
      embeds: [{
        title: "Support ticket update",
        color: 3447003,
        fields: [
          { name: "Ticket", value: `\`${ticketReference.id}\``, inline: true },
          { name: "Category", value: ticket.category || "other", inline: true },
          { name: "Subject", value: ticket.subject || "(no subject)" }
        ],
        footer: { text: "Open the support admin page to read and reply." }
      }]
    })
  });

  if (!response.ok) {
    throw new Error(`Discord webhook returned HTTP ${response.status}.`);
  }

  await messageSnapshot.ref.update({
    discordNotified: true,
    discordNotifiedAt: FieldValue.serverTimestamp()
  });
  console.log(`Discord notified for support ticket ${ticketReference.id}.`);
}

console.log(`Processed ${pendingMessages.size} pending support notification(s).`);
