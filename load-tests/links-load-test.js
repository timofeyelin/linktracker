import http from "k6/http";
import { Counter, Trend } from "k6/metrics";
import { check, sleep } from "k6";

const baseUrl = __ENV.BASE_URL || "http://localhost:5048";
const vus = Number(__ENV.VUS || "4");
const rampUp = __ENV.RAMP_UP || "1m";
const stageDuration = __ENV.STAGE_DURATION || "5m";
const chatStart = Number(__ENV.CHAT_START || "1777700000000000");
const chatCount = Number(__ENV.CHAT_COUNT || "1000");
const mutationEvery = Number(__ENV.MUTATION_EVERY || "101");
const runId = __ENV.RUN_ID || `${Date.now()}`;
const readOnly = (__ENV.READ_ONLY || "false").toLowerCase() === "true";
const thinkTimeMs = Number(__ENV.THINK_TIME_MS || "0");

export const options = {
  scenarios: {
    links_api: {
      executor: "ramping-vus",
      stages: [
        { duration: rampUp, target: vus },
        { duration: stageDuration, target: vus },
      ],
      gracefulRampDown: "10s",
    },
  },
  summaryTrendStats: ["avg", "min", "med", "p(50)", "p(95)", "p(99)", "max"],
};

const getDuration = new Trend("lt_get_duration", true);
const postDuration = new Trend("lt_post_duration", true);
const deleteDuration = new Trend("lt_delete_duration", true);

const getRequests = new Counter("lt_get_requests");
const postRequests = new Counter("lt_post_requests");
const deleteRequests = new Counter("lt_delete_requests");

const get200 = new Counter("lt_get_status_200");
const get500 = new Counter("lt_get_status_500");
const get502504 = new Counter("lt_get_status_502_504");
const getUnexpected = new Counter("lt_get_status_unexpected");

const post200 = new Counter("lt_post_status_200");
const post500 = new Counter("lt_post_status_500");
const post502504 = new Counter("lt_post_status_502_504");
const postUnexpected = new Counter("lt_post_status_unexpected");

const delete200 = new Counter("lt_delete_status_200");
const delete500 = new Counter("lt_delete_status_500");
const delete502504 = new Counter("lt_delete_status_502_504");
const deleteUnexpected = new Counter("lt_delete_status_unexpected");

let mutationLink = null;
let mutationChatId = null;
let mutationSequence = 0;

function chatIdForIteration() {
  return chatStart + ((__VU * 997 + __ITER) % chatCount);
}

function recordStatus(status, okCounter, internalCounter, gatewayCounter, unexpectedCounter) {
  if (status === 200) {
    okCounter.add(1);
  } else if (status === 500) {
    internalCounter.add(1);
  } else if (status === 502 || status === 504) {
    gatewayCounter.add(1);
  } else {
    unexpectedCounter.add(1);
  }
}

function requestHeaders(chatId) {
  return {
    "Tg-Chat-Id": `${chatId}`,
    "Content-Type": "application/json",
  };
}

function getLinks(chatId) {
  const response = http.get(`${baseUrl}/links?limit=100&offset=0`, {
    headers: requestHeaders(chatId),
    tags: { endpoint: "GET /links" },
  });

  getDuration.add(response.timings.duration);
  getRequests.add(1);
  recordStatus(response.status, get200, get500, get502504, getUnexpected);

  check(response, {
    "GET /links returned 200": (r) => r.status === 200,
  });
}

function addLink(chatId) {
  mutationSequence += 1;
  mutationLink = `https://github.com/load-mutation/vu-${__VU}-${runId}-${mutationSequence}`;
  mutationChatId = chatId;

  const response = http.post(
    `${baseUrl}/links`,
    JSON.stringify({ link: mutationLink, tags: [], filters: [] }),
    {
      headers: requestHeaders(chatId),
      tags: { endpoint: "POST /links" },
    },
  );

  postDuration.add(response.timings.duration);
  postRequests.add(1);
  recordStatus(response.status, post200, post500, post502504, postUnexpected);

  check(response, {
    "POST /links returned 200": (r) => r.status === 200,
  });

  if (response.status !== 200) {
    mutationLink = null;
    mutationChatId = null;
  }
}

function deleteLink(chatId) {
  const response = http.del(
    `${baseUrl}/links`,
    JSON.stringify({ link: mutationLink }),
    {
      headers: requestHeaders(chatId),
      tags: { endpoint: "DELETE /links" },
    },
  );

  deleteDuration.add(response.timings.duration);
  deleteRequests.add(1);
  recordStatus(response.status, delete200, delete500, delete502504, deleteUnexpected);

  check(response, {
    "DELETE /links returned 200": (r) => r.status === 200,
  });

  if (response.status === 200 || response.status === 404) {
    mutationLink = null;
    mutationChatId = null;
  }
}

export default function () {
  const chatId = chatIdForIteration();
  const shouldMutate = !readOnly && __ITER > 0 && __ITER % mutationEvery === 0;

  if (shouldMutate) {
    if (mutationLink === null) {
      addLink(chatId);
    } else {
      deleteLink(mutationChatId);
    }
  } else {
    getLinks(chatId);
  }

  if (thinkTimeMs > 0) {
    sleep(thinkTimeMs / 1000);
  }
}

export function handleSummary(data) {
  const summaryFile = __ENV.SUMMARY_FILE;

  if (!summaryFile) {
    return { stdout: JSON.stringify(data.metrics, null, 2) };
  }

  return {
    [summaryFile]: JSON.stringify(data, null, 2),
    stdout: `k6 summary written to ${summaryFile}\n`,
  };
}
