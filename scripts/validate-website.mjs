import { existsSync, readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const scriptDirectory = path.dirname(fileURLToPath(import.meta.url));
const websiteRoot = path.resolve(
  process.argv[2] ?? path.join(scriptDirectory, "..", "website", "public"),
);

function requireFile(relativePath) {
  const filePath = path.resolve(websiteRoot, relativePath);
  if (!filePath.startsWith(`${websiteRoot}${path.sep}`) || !existsSync(filePath)) {
    throw new Error(`Required website file is missing or invalid: ${relativePath}`);
  }
}

for (const file of [
  "index.html",
  "common.css",
  "common.js",
  "News.json",
  "pages/releases.html",
  "pages/news.html",
  "pages/faq.html",
  "data/help-questions.json",
  "pages/contact.html",
  "pages/about.html",
  "Tabasco.html",
  "firebase-config.js",
  "support-client.js",
  "support-page.js",
  "admin-support.js",
  "blog/index.html",
  "blog/index.json",
]) {
  requireFile(file);
}

const news = JSON.parse(readFileSync(path.join(websiteRoot, "News.json"), "utf8"));
if (!Array.isArray(news)) {
  throw new Error("News.json must contain an array.");
}

const newsIds = new Set();
for (const article of news) {
  if (
    typeof article.id !== "string" ||
    !article.id ||
    typeof article.title !== "string" ||
    !article.title ||
    Number.isNaN(Date.parse(article.date)) ||
    typeof article.contentFile !== "string" ||
    !/^[A-Za-z0-9._-]+\.md$/.test(article.contentFile)
  ) {
    throw new Error("News.json contains an entry with missing or invalid fields.");
  }

  if (newsIds.has(article.id)) {
    throw new Error(`News.json contains a duplicate id: ${article.id}`);
  }
  newsIds.add(article.id);
  requireFile(path.join("News", article.contentFile));
}

const helpTopics = JSON.parse(
  readFileSync(path.join(websiteRoot, "data", "help-questions.json"), "utf8"),
);
if (!Array.isArray(helpTopics)) {
  throw new Error("data/help-questions.json must contain an array.");
}

const topicIds = new Set();
const questionIds = new Set();
let helpQuestionCount = 0;
for (const topic of helpTopics) {
  if (
    typeof topic.id !== "string" ||
    !topic.id ||
    topicIds.has(topic.id) ||
    typeof topic.title !== "string" ||
    !topic.title ||
    !Array.isArray(topic.questions)
  ) {
    throw new Error("data/help-questions.json contains an invalid topic.");
  }
  topicIds.add(topic.id);

  for (const question of topic.questions) {
    if (
      typeof question.id !== "string" ||
      !question.id ||
      questionIds.has(question.id) ||
      typeof question.question !== "string" ||
      !question.question ||
      typeof question.answer !== "string" ||
      !question.answer
    ) {
      throw new Error("data/help-questions.json contains an invalid or duplicate question.");
    }
    questionIds.add(question.id);
    helpQuestionCount++;
  }
}

const posts = JSON.parse(readFileSync(path.join(websiteRoot, "blog", "index.json"), "utf8"));
if (!Array.isArray(posts)) {
  throw new Error("blog/index.json must contain an array.");
}

const postIds = new Set();
for (const post of posts) {
  if (
    typeof post.id !== "string" ||
    !post.id ||
    postIds.has(post.id) ||
    typeof post.title !== "string" ||
    !post.title ||
    Number.isNaN(Date.parse(post.date)) ||
    typeof post.file !== "string" ||
    !/^[A-Za-z0-9._-]+\.html$/.test(post.file)
  ) {
    throw new Error("blog/index.json contains an invalid article path.");
  }
  postIds.add(post.id);
  requireFile(path.join("blog", post.file));

  if (post.thumbnail) {
    requireFile(path.join("images", post.thumbnail));
  }
}

console.log(
  `Website content validation passed: ${news.length} news articles, ${posts.length} blog posts, ${helpQuestionCount} FAQ questions.`,
);
