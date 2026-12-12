(function () {
  "use strict";
  if (window.__malcoTab) return;
  window.__malcoTab = true;

  var script = document.currentScript;
  var base = script ? script.src.replace(/tab\.js(\?.*)?$/, "") : "";
  var locale = (/[?&]locale=([^&]*)/.exec(location.search) || [])[1] || "";
  var before = window.__malcoText || {};

  var state = null;
  var stateKey = "";
  var shown = false;
  var opened = false;
  var requested = false;
  var dialog = false;
  var tab = null;
  var pane = null;
  var nav = null;
  var tabs = null;
  var nativeActive = null;
  var screen = null;
  var panel = null;
  var layer = null;
  var view = { cat: "general", open: null, race: -1, query: "", scrolls: {} };
  var reported = false;
  var refreshTimer = 0;
  var fitted = false;
  var failures = 0;
  var returnFocus = null;
  var pictures = {};
  var composing = false;
  var holding = false;
  var pending = false;
  var icons = null;
  var iconsAsked = false;
  var game = { socket: null, id: "" };

  (function () {
    var proto = window.WebSocket && window.WebSocket.prototype;
    if (!proto) return;
    var raw = proto.send;
    proto.send = function (data) {
      if (typeof data === "string" && data.indexOf("\"routes\"") >= 0) {
        game.socket = this;
        try {
          game.id = JSON.parse(data).requestId;
        } catch (ignored) {
        }
      }
      return raw.apply(this, arguments);
    };
  })();

  function sound(id) {
    var socket = game.socket;
    if (!socket || socket.readyState !== 1) return;
    try {
      socket.send(JSON.stringify({ requestId: game.id, routes: ["allExceptMe"], data: { endpoint: "PlaySound", data: { id: id } } }));
    } catch (ignored) {
    }
  }

  function report(message) {
    if (reported) return;
    reported = true;
    try {
      fetch(base + "log", { method: "POST", body: String(message).slice(0, 300) }).catch(function () {});
    } catch (ignored) {
    }
  }

  function request(path, body) {
    var init = body === undefined ? {} : { method: "POST", body: JSON.stringify(body) };
    return fetch(base + path, init).then(function (response) {
      if (!response.ok) throw new Error(path + " " + response.status);
      return response.json();
    }).then(function (value) {
      link(true);
      return value;
    }, function (error) {
      link(false);
      throw error;
    });
  }

  function notify(open) {
    try {
      fetch(base + "action", { method: "POST", body: JSON.stringify({ name: "screen", open: open }) }).catch(ignore);
    } catch (ignored) {
    }
  }

  function link(ok) {
    var was = failures > 0;
    failures = ok ? 0 : failures + 1;
    if (was === failures > 0) return;
    if (tab) tab.classList.toggle("malco-offline", failures > 0);
    redraw();
  }

  function ignore() {}

  function load(first) {
    return request("state?locale=" + encodeURIComponent(locale) + (first ? "&open=1" : "")).then(apply);
  }

  function send(body) {
    return request("set", body).then(apply, function () {
      return load(false).catch(ignore);
    });
  }

  function act(name) {
    return request("action", { name: name }).then(function (next) {
      apply(next);
      return true;
    }, function () { return false; });
  }

  function apply(next) {
    try {
      update(next);
    } catch (error) {
      report("render failed: " + error.message);
      throw error;
    }
  }

  function update(next) {
    var key = JSON.stringify(next);
    if (key === stateKey) return;
    stateKey = key;
    state = next;
    if (next.icons && opened) loadIcons();
    if (tab) label();
    if (tab && !fitted) fitTab();
    if (pane && shown) renderPane();
    if (opened || dialog) renderScreen();
    if (!opened && next.open) {
      show(true);
      openScreen();
      requested = opened;
    }
  }

  function t(name) {
    if (state && state.text[name] !== undefined) return state.text[name];
    return before[name] || "";
  }

  function offline() {
    return t("offline");
  }

  function el(tag, className, text) {
    var node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined && text !== null) node.textContent = text;
    return node;
  }

  function hotLabel(node, text, key) {
    node.appendChild(document.createTextNode(key ? text + " (" : text));
    if (!key) return node;
    node.appendChild(el("span", "quickLinkHighlight", key));
    node.appendChild(document.createTextNode(")"));
    return node;
  }

  function pressable(node, onPress) {
    var run = function (event) {
      event.preventDefault();
      event.stopPropagation();
      onPress(node);
    };
    node.addEventListener("click", run);
    node.addEventListener("keydown", function (event) {
      if (event.keyCode === 13 || event.keyCode === 32) run(event);
    });
    return node;
  }

  function gameButton(className, text, key, dataKey, onPress, disabled, refused) {
    var node = hotLabel(el("button", "Button" + (className ? " " + className : "") + (disabled ? " disabled" : "")), text, key);
    node.type = "button";
    if (disabled) node.setAttribute("aria-disabled", "true");
    if (dataKey) node.setAttribute("data-k", dataKey);
    node.addEventListener("click", function (event) {
      event.preventDefault();
      event.stopPropagation();
      if (!disabled) onPress(node);
      else if (refused) refused();
    });
    return node;
  }

  function nudge(root) {
    var reason = root && root.querySelector(".m-reason");
    if (!reason) return;
    reason.classList.remove("pulseColor");
    void reason.offsetWidth;
    reason.classList.add("pulseColor");
    clearTimeout(reason.timer);
    reason.timer = setTimeout(function () { reason.classList.remove("pulseColor"); }, 2400);
  }

  function prose(node, text, loose) {
    String(text || "").replace(/([.!?])\s+/g, "$1\n").split("\n").forEach(function (sentence) {
      var line = el("span", "m-line");
      var words = sentence.split(" ");
      if (!loose && words.length > 2) words.splice(-2, 2, words[words.length - 2] + " " + words[words.length - 1]);
      words.forEach(function (word, index) {
        if (index) line.appendChild(document.createTextNode(" "));
        line.appendChild(el("span", "m-word", word));
      });
      node.appendChild(line);
    });
    return node;
  }

  function label() {
    tab.textContent = "";
    hotLabel(tab, t("tab"), t("hotkey"));
  }

  function fitTab() {
    var labels = nav.querySelectorAll(".Tab-label");
    if (labels.length < 2 || labels[labels.length - 1] !== tab) return;
    fitted = true;
    var need = tab.getBoundingClientRect().bottom - labels[labels.length - 2].getBoundingClientRect().bottom;
    if (need <= 0) return;
    var least = 2 * window.innerHeight / 480;
    var room = [];
    var total = 0;
    for (var i = 0; i < labels.length; i++) {
      var style = getComputedStyle(labels[i]);
      var spare = Math.max(0, parseFloat(style.paddingTop) + parseFloat(style.paddingBottom) - least);
      room.push(spare);
      total += spare;
    }
    if (total <= 0) return;
    var share = Math.min(1, need / total);
    for (var j = 0; j < labels.length; j++) {
      var current = getComputedStyle(labels[j]);
      var cut = room[j] * share / 2;
      labels[j].style.paddingTop = parseFloat(current.paddingTop) - cut + "px";
      labels[j].style.paddingBottom = parseFloat(current.paddingBottom) - cut + "px";
    }
  }

  function checkbox(value, title, dataKey, onChange, disabled, extra, hint) {
    var box = el("div", "CheckboxContainer");
    var mark = el("div", "Checkbox" + (disabled ? " disabled" : ""));
    var fill = el("div", value ? "Checkbox-fill" : "");
    mark.appendChild(fill);
    box.appendChild(mark);
    if (extra) box.appendChild(extra);
    if (title !== null) box.appendChild(el("div", "CheckboxLabel", title));
    if (hint) {
      box.setAttribute("data-action", "tooltip");
      box.appendChild(el("div", "CheckboxTooltipQuestionMark" + (disabled ? " disabled" : ""), "?"));
      box.appendChild(el("div", "ToolTip", hint));
    }
    box.tabIndex = disabled ? -1 : 0;
    box.setAttribute("role", "checkbox");
    box.setAttribute("aria-checked", value ? "true" : "false");
    if (title) box.setAttribute("aria-label", title);
    if (dataKey) box.setAttribute("data-k", dataKey);
    return pressable(box, function () {
      if (disabled) return;
      value = box.getAttribute("aria-checked") !== "true";
      fill.className = value ? "Checkbox-fill" : "";
      box.setAttribute("aria-checked", value ? "true" : "false");
      sound("SND_BUTTON");
      onChange(value, box);
    });
  }

  function checkRow(value, title, dataKey, onChange, disabled, hint) {
    var group = el("div", "OptionsPane-form-group");
    var holder = el("label", "OptionsPane-label no-margin OptionsPane-checkboxComponent" + (disabled ? " disabled" : ""));
    holder.appendChild(checkbox(value, title, dataKey, onChange, disabled, null, hint));
    group.appendChild(holder);
    return group;
  }

  function radioForm(choices, value, dataKey, onChange, disabled) {
    var holder = el("div", "radioButtonForm" + (disabled ? " disabled" : ""));
    var form = el("form");
    form.addEventListener("submit", function (event) { event.preventDefault(); });
    var marks = [];
    holder.setAttribute("role", "radiogroup");
    choices.forEach(function (choice, index) {
      var radio = el("div", "radio");
      var input = el("input", "radioWidget");
      input.type = "radio";
      input.tabIndex = -1;
      input.disabled = !!disabled;
      var text = el("label");
      var dot = el("span", "radioVisual" + (disabled ? " disabled" : ""));
      text.appendChild(dot);
      text.appendChild(document.createTextNode(choice[1]));
      radio.appendChild(input);
      radio.appendChild(text);
      radio.tabIndex = disabled ? -1 : 0;
      radio.setAttribute("role", "radio");
      radio.setAttribute("aria-label", choice[1]);
      radio.setAttribute("data-k", dataKey + "." + index);
      var mark = function (on) {
        input.checked = on;
        dot.classList.toggle("radioVisualChecked", on);
        radio.setAttribute("aria-checked", on ? "true" : "false");
      };
      mark(choice[0] === value);
      marks.push(mark);
      pressable(radio, function () {
        if (disabled || input.checked) return;
        marks.forEach(function (other, i) { other(i === index); });
        sound("SND_BUTTON");
        onChange(choice[0], radio);
      });
      form.appendChild(radio);
    });
    holder.appendChild(form);
    return holder;
  }

  function radios(title, choices, value, dataKey, onChange, disabled) {
    var group = el("div", "OptionsPane-form-group");
    group.appendChild(el("label", "OptionsPane-label" + (disabled ? " disabled" : ""), title));
    group.appendChild(radioForm(choices, value, dataKey, onChange, disabled));
    return group;
  }

  function slider(option, dataKey) {
    var text = function (value) {
      return +value === option.max && option.last ? option.last : option.format.replace("{0}", value);
    };
    var group = el("div", "OptionsPane-form-group");
    var head = el("div", "MouseSensitivity-header");
    head.appendChild(el("label", "OptionsPaneRange-label MouseSensitivty-label-adjustment", option.title));
    var now = el("div", "MouseSensitivty-percentage-value", text(option.value));
    head.appendChild(now);
    group.appendChild(head);
    var holder = el("div", "sliderHolder");
    holder.setAttribute("data-label-min", text(option.min));
    holder.setAttribute("data-label-max", text(option.max));
    var back = el("div", "range backRange");
    var track = el("input");
    track.type = "range";
    track.tabIndex = -1;
    back.appendChild(track);
    holder.appendChild(back);
    var ticks = el("ul", "rangeLabels");
    var count = Math.round((option.max - option.min) / option.step) + 1;
    for (var i = 0; i < (count > 21 ? 7 : count); i++) ticks.appendChild(el("li"));
    holder.appendChild(ticks);
    var front = el("div", "range frontRange");
    var input = el("input");
    input.type = "range";
    input.min = option.min;
    input.max = option.max;
    input.step = option.step;
    input.value = option.value;
    input.setAttribute("data-k", dataKey);
    input.setAttribute("aria-label", option.title);
    var last = option.value;
    input.addEventListener("input", function () { now.textContent = text(input.value); });
    input.addEventListener("change", function () {
      var next = parseInt(input.value, 10);
      now.textContent = text(next);
      if (next === last) return;
      last = next;
      sound("SND_BUTTON");
      send({ kind: option.set.kind, key: option.set.key, value: next });
    });
    front.appendChild(input);
    holder.appendChild(front);
    group.appendChild(holder);
    return group;
  }

  function each(option, visit) {
    option.races.forEach(function (race, r) {
      race.groups.forEach(function (group, g) {
        group.items.forEach(function (item) { visit(item, race, group, r, g); });
      });
    });
  }

  function keysOf(items) {
    var keys = [];
    items.forEach(function (item) { keys = keys.concat(item[0].split("|")); });
    return keys;
  }

  function features(visit) {
    state.categories.forEach(function (category) { category.features.forEach(function (feature) { visit(feature, category); }); });
  }

  function findFeature(id) {
    var found = null;
    features(function (feature) { if (feature.id === id) found = feature; });
    return found;
  }

  function featureCategory(id) {
    var found = null;
    features(function (feature, category) { if (feature.id === id) found = category.id; });
    return found;
  }

  function hasPage(feature) {
    return feature.options.length > 0;
  }

  function featureSet(feature) {
    return function (value) { send({ kind: feature.set.kind, key: feature.set.key, value: value }); };
  }

  function settingRow(title, desc, value, dataKey, onChange, openPage, shot) {
    var row = el("div", "OptionsPane-form-group m-feature" + (openPage ? " m-has-page" : "") + (shot ? " m-has-shot" : ""));
    var box = value === null ? el("span", "m-box-slot") : checkbox(value, null, (openPage ? "s." : "") + dataKey, onChange);
    if (value !== null) box.setAttribute("aria-label", title);
    row.appendChild(box);
    var text = el(openPage ? "button" : "div", "m-text");
    if (shot) text.appendChild(shot);
    var words = el("span", "m-words");
    words.appendChild(el("span", "m-name", title));
    if (desc) words.appendChild(prose(el("span", "OptionsPane-description m-desc"), desc));
    text.appendChild(words);
    if (openPage) {
      text.type = "button";
      text.setAttribute("data-k", dataKey);
      text.appendChild(el("span", "m-chevron", "›"));
      pressable(text, openPage);
    } else if (value !== null) {
      text.addEventListener("click", function () { box.click(); });
    }
    row.appendChild(text);
    return row;
  }

  function featureRow(feature) {
    var page = hasPage(feature) ? function () { openFeature(feature.id); } : null;
    return settingRow(feature.title, feature.desc, feature.set ? feature.value : null, "f." + feature.id, featureSet(feature), page,
      feature.picture ? picture(feature.id) : null);
  }

  function bodyNode() {
    return panel ? panel.querySelector(".m-body") : null;
  }

  function openFeature(id) {
    var body = bodyNode();
    if (body && !view.open && !view.query.trim()) view.scrolls[view.cat] = body.scrollTop;
    view.open = id;
    view.query = "";
    view.cat = featureCategory(id) || view.cat;
    view.race = typeof state.race === "number" && state.race >= 0 ? state.race : -1;
    renderScreen(0);
    focusKey("back");
  }

  function closeFeature() {
    var from = view.open;
    view.open = null;
    renderScreen(view.scrolls[view.cat] || 0);
    focusKey("f." + from);
  }

  function hotkeyOf(item) {
    return (item && item.hotkey || "").toUpperCase();
  }

  function navItems() {
    return [{ id: "general", title: t("general"), key: t("generalKey").toUpperCase() }].concat(state.categories.map(function (category) {
      return { id: category.id, title: category.title, key: hotkeyOf(category) };
    }));
  }

  function pickCategory(id) {
    view.cat = id;
    view.open = null;
    view.query = "";
    renderScreen(view.scrolls[id] || 0);
    focusKey("nav." + id);
  }

  function goCategory(id) {
    var searching = !!view.query.trim();
    if (view.cat === id && !view.open && !searching) {
      focusKey("nav." + id);
      return;
    }
    var body = bodyNode();
    if (body && !view.open && !searching) view.scrolls[view.cat] = body.scrollTop;
    pickCategory(id);
  }

  function matchPadding(box) {
    if (!nav) return;
    var theirs = nav.querySelectorAll(".Tab-label");
    var mine = box.querySelectorAll(".Tab-label");
    for (var i = 0; i < mine.length && i < theirs.length; i++) {
      mine[i].style.paddingTop = theirs[i].style.paddingTop;
      mine[i].style.paddingBottom = theirs[i].style.paddingBottom;
    }
  }

  function navNode() {
    var box = el("nav", "Tab-nav");
    box.setAttribute("role", "tablist");
    box.appendChild(el("label", "Tab-label Tab-title", t("title")));
    navItems().forEach(function (item) {
      var current = view.cat === item.id;
      var node = hotLabel(el("div", "Tab-label m-navitem" + (current ? " active" : "")), item.title, item.key);
      node.tabIndex = 0;
      node.setAttribute("role", "tab");
      node.setAttribute("aria-selected", current ? "true" : "false");
      node.setAttribute("data-k", "nav." + item.id);
      pressable(node, function () { goCategory(item.id); });
      box.appendChild(node);
    });
    box.appendChild(el("div", "Tab-nav-fill"));
    matchPadding(box);
    return box;
  }

  function generalNodes(body) {
    body.appendChild(el("h3", null, t("general")));
    body.appendChild(settingRow(t("hudVisible"), t("hudVisibleHint"), state.hud.value, "hud", function (value) {
      send({ kind: "hud-visible", value: value });
    }, null));
    body.appendChild(settingRow(t("startGame"), t("startGameHint"), state.start.value, "start", function (value) {
      send({ kind: "start-game", value: value });
    }, null));
    body.appendChild(radios(t("language"), state.language.choices, state.language.value, "language", function (value) {
      send({ kind: "language", value: value });
    }));
    var reset = el("div", "OptionsPane-form-group m-reset");
    reset.appendChild(gameButton(null, t("reset"), null, "reset", openDialog, failures > 0));
    reset.appendChild(el("div", "OptionsPane-description m-desc", t("resetBody")));
    body.appendChild(reset);
  }

  function categoryNodes(category, body) {
    body.appendChild(el("h3", null, category.title));
    category.features.forEach(function (feature) { body.appendChild(featureRow(feature)); });
  }

  function optionNode(feature, option, index) {
    var key = "opt." + feature.id + "." + index;
    if (option.type === "items") return itemsBlock(option, key);
    if (option.type === "modes") return modesBlock(option, key);
    if (option.type === "range") return slider(option, key);
    return radios(option.title, option.choices, option.value, key, function (value) {
      send({ kind: option.set.kind, key: option.set.key, value: value });
    });
  }

  function picture(id) {
    if (pictures[id]) return pictures[id];
    var shot = pictures[id] = el("img", "m-shot");
    var failed = function () { delete pictures[id]; };
    shot.alt = "";
    fetch(base + "picture?id=" + encodeURIComponent(id)).then(function (response) {
      if (!response.ok) throw new Error("picture " + response.status);
      return response.blob();
    }).then(function (blob) {
      var reader = new FileReader();
      reader.onload = function () { shot.src = reader.result; };
      reader.onerror = failed;
      reader.readAsDataURL(blob);
    }).catch(failed);
    return shot;
  }

  function featureNodes(feature, body) {
    var head = el("div", "m-page-head");
    body.parentNode.insertBefore(head, body);
    head.appendChild(gameButton("m-back", "‹ " + t("back"), null, "back", closeFeature));
    var list = el("div", "m-options" + (feature.set && !feature.value ? " m-off" : ""));
    if (feature.set) {
      var box = checkbox(feature.value, feature.title, "s." + feature.id, function (value) {
        list.classList.toggle("m-off", !value);
        featureSet(feature)(value);
      });
      box.classList.add("m-page-title");
      head.appendChild(box);
    } else head.appendChild(el("h3", "m-page-title", feature.title));
    body.appendChild(prose(el("p", "OptionsPane-description m-lead"), feature.detail || feature.desc));
    feature.options.forEach(function (option, index) { list.appendChild(optionNode(feature, option, index)); });
    body.appendChild(list);
  }

  function raceOrder(option) {
    var order = option.races.map(function (race, index) { return index; });
    if (typeof state.race === "number" && state.race >= 0 && state.race < order.length) {
      order.splice(state.race, 1);
      order.unshift(state.race);
    }
    return order;
  }

  function blockHead(option, key) {
    var head = el("div", "m-block-head");
    head.appendChild(el("h3", null, option.title));
    if (option.races.length > 1) {
      var choices = [[-1, t("all")]].concat(raceOrder(option).map(function (index) { return [index, option.races[index].label]; }));
      head.appendChild(radioForm(choices, view.race, key + ".race", function (value) {
        view.race = value;
        renderScreen();
      }));
    }
    if (!icons && state && !state.icons) {
      var block = el("div");
      block.appendChild(head);
      block.appendChild(el("p", "OptionsPane-description m-note", t("iconsLoading")));
      return block;
    }
    return head;
  }

  function columns() {
    var body = bodyNode();
    var unit = parseFloat(getComputedStyle(screen).fontSize) || 20;
    var width = body ? body.clientWidth : 0;
    return Math.max(2, Math.min(5, Math.floor(width / (unit * 10)) || 3));
  }

  function bulk(option, items, key) {
    var allOn = items.every(function (item) { return item[2]; });
    return gameButton("m-small", allOn ? t("allOff") : t("allOn"), null, key, function () {
      sound("SND_BUTTON");
      send({ kind: option.set.kind, keys: keysOf(items), value: !allOn });
    });
  }

  function tiles(option, items, key, across) {
    var box = el("div", "m-grid");
    items.forEach(function (item) {
      var tile = checkbox(item[2], item[1], key + "." + item[0], function (value) {
        send({ kind: option.set.kind, keys: item[0].split("|"), value: value });
      }, false, iconNode(item[0]) || el("span", "m-icon m-icon-empty"));
      tile.classList.add("m-tile");
      var name = tile.querySelector(".CheckboxLabel");
      name.textContent = "";
      prose(name, item[1], true);
      tile.style.width = 100 / across + "%";
      box.appendChild(tile);
    });
    return box;
  }

  function packs(option, groups, key) {
    var cols = columns();
    var box = el("div", "m-packs");
    var labelled = groups.some(function (group) { return group.label; });
    groups.forEach(function (group, g) {
      var across = Math.min(group.items.length, cols);
      var part = el("div", "m-pack");
      part.style.width = 100 * across / cols + "%";
      if (labelled) {
        var line = el("div", "m-group-head");
        line.appendChild(el("span", "m-group-title", group.label || ""));
        if (group.items.length > 1 && groups.length > 1) line.appendChild(bulk(option, group.items, key + ".bulk." + g));
        part.appendChild(line);
      }
      part.appendChild(tiles(option, group.items, key + ".item", across));
      box.appendChild(part);
    });
    return box;
  }

  function sectionHead(title, count) {
    var head = el("div", "m-section-head");
    var name = el("span", "m-heading", title);
    if (count) name.appendChild(el("span", "m-count", count));
    head.appendChild(name);
    return head;
  }

  function hitHead(feature, option, key, list) {
    var title = feature.title + " · " + option.title;
    if (!feature.set) return sectionHead(title);
    var head = el("div", "m-section-head");
    var note = el("span", "m-off-note", feature.value ? "" : t("featureOff"));
    var box = checkbox(feature.value, title, key + ".on", function (value) {
      list.classList.toggle("m-off", !value);
      note.textContent = value ? "" : t("featureOff");
      featureSet(feature)(value);
    });
    box.classList.add("m-heading");
    head.appendChild(box);
    head.appendChild(note);
    return head;
  }

  function itemsBlock(option, key) {
    var block = el("div", "m-block");
    block.appendChild(blockHead(option, key));
    raceOrder(option).forEach(function (r) {
      if (option.races.length > 1 && view.race >= 0 && view.race !== r) return;
      var race = option.races[r];
      var groups = race.groups.filter(function (group) { return group.items.length; });
      if (!groups.length) return;
      var all = [];
      groups.forEach(function (group) { all = all.concat(group.items); });
      var section = el("div", "m-section");
      var head = sectionHead(race.label, all.filter(function (item) { return item[2]; }).length + " / " + all.length);
      if (all.length > 1) head.appendChild(bulk(option, all, key + ".bulk." + r));
      section.appendChild(head);
      section.appendChild(packs(option, groups, key + "." + r));
      block.appendChild(section);
    });
    return block;
  }

  function mostAbilities(option, words) {
    var most = 0;
    option.races.forEach(function (race) {
      race.units.forEach(function (unit) {
        var count = unit.choices.filter(function (choice) { return words.indexOf(choice[0]) < 0; }).length;
        if (count > most) most = count;
      });
    });
    return most;
  }

  function slot(className, withIcon) {
    var node = el("div", "m-slot " + className);
    if (withIcon) {
      node.classList.add("CheckboxContainer");
      node.appendChild(el("div", "Checkbox"));
      node.appendChild(el("span", "m-icon"));
    }
    return node;
  }

  function markBox(box, on) {
    box.querySelector(".Checkbox").firstChild.className = on ? "Checkbox-fill" : "";
    box.setAttribute("aria-checked", on ? "true" : "false");
  }

  function markRadio(radio, on) {
    radio.querySelector("input").checked = on;
    radio.querySelector(".radioVisual").classList.toggle("radioVisualChecked", on);
    radio.setAttribute("aria-checked", on ? "true" : "false");
  }

  function modeRow(unit, option) {
    var words = option.words || [];
    var hidden = words[0];
    var picked = unit.value === hidden ? [] : unit.value.split(",");
    var key = "mode." + unit.set.key;
    var row = el("div", "m-mode");
    var name = el("span", "m-mode-name");
    var icon = iconNode(unit.icon);
    if (icon) name.appendChild(icon);
    name.appendChild(el("span", "m-mode-label", unit.label));
    row.appendChild(name);
    var line = el("div", "m-picks");
    line.setAttribute("role", "group");
    line.setAttribute("aria-label", unit.label);
    var caption = el("span", "m-mode-caption");
    var none = null;
    var boxes = [];
    var cells = [];
    var chosenNames = function () {
      return boxes.filter(function (box) { return box.getAttribute("aria-checked") === "true" && box.hasAttribute("data-name"); })
        .map(function (box) { return box.getAttribute("data-name"); }).join(", ");
    };
    var restore = function () {
      caption.textContent = chosenNames();
      caption.title = caption.textContent;
      caption.classList.remove("m-preview");
    };
    var changed = function () {
      var value = boxes.filter(function (box) { return box.getAttribute("aria-checked") === "true"; })
        .map(function (box) { return box.getAttribute("data-value"); }).join(",") || hidden;
      if (none) markRadio(none, value === hidden);
      restore();
      send({ kind: unit.set.kind, key: unit.set.key, value: value });
    };
    unit.choices.forEach(function (choice, index) {
      var cell;
      if (choice[0] === hidden) {
        cell = radioForm([choice], picked.length ? null : hidden, key + ".none", function () {
          boxes.forEach(function (box) { markBox(box, false); });
          changed();
        });
        none = cell.querySelector(".radio");
      } else {
        var word = words.indexOf(choice[0]) >= 0;
        cell = checkbox(picked.indexOf(choice[0]) >= 0, word ? choice[1] : null, key + "." + index, changed, false,
          word ? null : iconNode(choice[2] || choice[0]) || el("span", "m-icon m-icon-empty"));
        cell.setAttribute("data-value", choice[0]);
        cell.setAttribute("aria-label", choice[1]);
        if (!word) cell.setAttribute("data-name", choice[1]);
        boxes.push(cell);
      }
      cell.classList.add("m-pick");
      cells.push(cell);
    });
    words.forEach(function (word, column) {
      var index = unit.choices.map(function (choice) { return choice[0]; }).indexOf(word);
      var cell = index >= 0 ? cells[index] : slot("");
      cell.classList.add("m-col");
      cell.setAttribute("data-col", column);
      line.appendChild(cell);
    });
    var abilities = cells.filter(function (cell) { return !cell.classList.contains("m-col"); });
    abilities.forEach(function (cell) {
      line.appendChild(cell);
      var preview = function () {
        caption.textContent = "";
        caption.classList.add("m-preview");
        var tip = caption.appendChild(el("span", "m-tip", cell.getAttribute("data-name")));
        var body = bodyNode();
        var room = body ? body.getBoundingClientRect() : { left: 0, top: 0 };
        var over = tip.getBoundingClientRect().right - (room.left + (body ? body.clientWidth : window.innerWidth));
        if (over > 0) tip.style.left = -over + "px";
        var box = tip.getBoundingClientRect();
        var spot = cell.getBoundingClientRect();
        var cursorBody = 32;
        if (box.left >= spot.right + cursorBody) return;
        var above = spot.top - box.bottom;
        tip.style.top = (box.top + above >= room.top ? above : spot.bottom + cursorBody - box.top) + "px";
      };
      cell.addEventListener("mouseenter", preview);
      cell.addEventListener("focus", preview);
      cell.addEventListener("mouseleave", restore);
      cell.addEventListener("blur", restore);
    });
    for (var spare = abilities.length; spare < mostAbilities(option, words); spare++) line.appendChild(slot("m-icon-slot", true));
    restore();
    row.appendChild(line);
    row.appendChild(caption);
    return row;
  }

  function modesBlock(option, key) {
    var block = el("div", "m-block");
    block.appendChild(blockHead(option, key));
    raceOrder(option).forEach(function (r) {
      if (option.races.length > 1 && view.race >= 0 && view.race !== r) return;
      var race = option.races[r];
      if (!race.units.length) return;
      var section = el("div", "m-section");
      section.appendChild(sectionHead(race.label));
      race.units.forEach(function (unit) { section.appendChild(modeRow(unit, option)); });
      block.appendChild(section);
    });
    return block;
  }

  function matches(text, query) {
    return !!text && text.toLowerCase().indexOf(query) >= 0;
  }

  function featureMatches(feature, query) {
    if (matches(feature.title, query) || matches(feature.desc, query) || matches(feature.detail, query)) return true;
    return feature.options.some(function (option) { return optionMatches(option, query); });
  }

  function optionMatches(option, query) {
    if (matches(option.title, query)) return true;
    return option.type === "choice" && option.choices.some(function (choice) { return matches(choice[1], query); });
  }

  function resultNodes(body) {
    var query = view.query.trim().toLowerCase();
    var found = 0;
    features(function (feature) {
      if (!featureMatches(feature, query)) return;
      found++;
      body.appendChild(featureRow(feature));
    });
    features(function (feature) {
      feature.options.forEach(function (option, index) {
        var key = "hit." + feature.id + "." + index;
        var section = el("div", "m-section");
        var list = el("div", "m-options" + (feature.set && !feature.value ? " m-off" : ""));
        section.appendChild(hitHead(feature, option, key, list));
        section.appendChild(list);
        if (option.type === "items") {
          var hits = [];
          each(option, function (item) { if (matches(item[1], query) || matches(item[3], query)) hits.push(item); });
          if (!hits.length) return;
          found += hits.length;
          list.appendChild(tiles(option, hits, key, columns()));
          body.appendChild(section);
        } else if (option.type === "modes") {
          var units = [];
          option.races.forEach(function (race) {
            race.units.forEach(function (unit) { if (matches(unit.label, query)) units.push(unit); });
          });
          if (!units.length) return;
          found += units.length;
          units.forEach(function (unit) { list.appendChild(modeRow(unit, option)); });
          body.appendChild(section);
        }
      });
    });
    if (!found) body.appendChild(el("p", "OptionsPane-description m-empty", t("noMatch")));
  }

  function iconNode(key) {
    if (!icons || !key) return null;
    var index = icons.keys.indexOf(key.split("|")[0]);
    if (index < 0) return null;
    if (!icons.urls[index]) {
      var canvas = document.createElement("canvas");
      canvas.width = icons.w;
      canvas.height = icons.h;
      var context = canvas.getContext("2d");
      var image = context.createImageData(icons.w, icons.h);
      var size = icons.w * icons.h * 4;
      image.data.set(icons.pixels.subarray(index * size, (index + 1) * size));
      context.putImageData(image, 0, 0);
      icons.urls[index] = canvas.toDataURL();
    }
    var node = el("img", "m-icon");
    node.alt = "";
    node.src = icons.urls[index];
    return node;
  }

  function loadIcons() {
    if (iconsAsked || !state || !state.icons) return;
    iconsAsked = true;
    fetch(base + "icons").then(function (response) {
      if (response.status !== 200) return null;
      return response.arrayBuffer();
    }).then(function (buffer) {
      if (!buffer) {
        iconsAsked = false;
        return;
      }
      var length = new DataView(buffer).getUint32(0, true);
      var head = JSON.parse(new TextDecoder("utf-8").decode(new Uint8Array(buffer, 4, length)));
      icons = { w: head.w, h: head.h, keys: head.keys, pixels: new Uint8ClampedArray(buffer, 4 + length), urls: [] };
      redraw();
    }).catch(function () { iconsAsked = false; });
  }

  function searchBox() {
    var search = el("input", "m-search");
    search.type = "search";
    search.placeholder = t("search") + " (Ctrl+F)";
    search.setAttribute("aria-label", t("search"));
    search.value = view.query;
    search.setAttribute("data-k", "search");
    var changed = function () {
      var before = view.query.trim();
      view.query = search.value;
      if (view.query.trim()) view.open = null;
      renderScreen(before === view.query.trim() ? undefined : view.query.trim() ? 0 : view.scrolls[view.cat] || 0);
    };
    search.addEventListener("input", function () { if (!composing) changed(); });
    search.addEventListener("compositionstart", function () { composing = true; });
    search.addEventListener("compositionend", function () {
      composing = false;
      changed();
    });
    return search;
  }

  function topNodes(top) {
    var status = el("div", "OptionsPane-description m-status" + (failures ? " m-alert" : ""), failures ? offline() : state ? state.status : "");
    if (!failures && state && state.update) {
      if (state.update.action) status.appendChild(gameButton("m-small m-update", state.update.label, null, "update", function () { act(state.update.action); }));
      else status.appendChild(el("span", "m-update", state.update.label));
    }
    top.appendChild(status);
    var find = el("div", "m-find");
    find.appendChild(searchBox());
    top.appendChild(find);
  }

  function editAction() {
    var found = null;
    (state && state.actions || []).forEach(function (item) { if (item.action === "edit") found = item; });
    return found;
  }

  function footNode() {
    var foot = el("div", "OptionsPanel-nav OptionsPanel-nav--bottom");
    var left = el("div", "Button-group float-left");
    var edit = editAction();
    var reason = el("div", "OptionsPane-description m-reason", edit && edit.disabled || "");
    if (edit) {
      left.appendChild(gameButton(null, edit.label, hotkeyOf(edit), "action.edit", function () { run(edit); },
        !!edit.disabled || failures > 0, function () { nudge(foot); }));
    }
    var right = el("div", "Button-group float-right");
    right.appendChild(gameButton(null, t("close"), closeKey(), "close", closeScreen));
    if (left.firstChild) foot.appendChild(left);
    foot.appendChild(reason);
    foot.appendChild(right);
    return foot;
  }

  function closeKey() {
    return t("closeKey").toUpperCase();
  }

  function letter(event) {
    if (event.keyCode >= 65 && event.keyCode <= 90) return String.fromCharCode(event.keyCode);
    var code = /^Key([A-Z])$/.exec(event.code || "");
    return code ? code[1] : "";
  }

  function screenHotkey(key) {
    var found = null;
    navItems().forEach(function (item) { if (item.key === key) found = item; });
    if (found) {
      sound("GLUSND_MOUSE_DOWN");
      goCategory(found.id);
      return true;
    }
    var edit = editAction();
    if (edit && hotkeyOf(edit) === key) {
      if (!edit.disabled && !failures) run(edit);
      else nudge(panel);
      return true;
    }
    if (closeKey() === key) {
      closeScreen();
      return true;
    }
    return false;
  }

  function run(item) {
    act(item.action).then(function (ok) {
      if (!ok || item.action !== "edit") return;
      closeScreen();
      closeOptions();
    });
  }

  function redraw() {
    if (opened || dialog) renderScreen();
    if (pane && shown) renderPane();
  }

  function optionsOk() {
    return document.querySelector("#root .OptionsPanel-nav--bottom .float-right .Button");
  }

  function closeOptions() {
    var ok = optionsOk();
    if (ok) ok.click();
    else report("the settings screen has no OK button to close it");
  }

  function focusKey(key) {
    if (!key || !screen) return false;
    var nodes = screen.querySelectorAll("[data-k]");
    for (var i = 0; i < nodes.length; i++) {
      if (nodes[i].getAttribute("data-k") === key && !nodes[i].disabled) {
        nodes[i].focus();
        return true;
      }
    }
    return false;
  }

  function mainNodes(body) {
    var open = view.open && findFeature(view.open);
    if (view.query.trim()) {
      view.open = null;
      resultNodes(body);
    } else if (open) {
      featureNodes(open, body);
    } else {
      view.open = null;
      var shownCategory = null;
      state.categories.forEach(function (category) { if (category.id === view.cat) shownCategory = category; });
      if (!shownCategory) view.cat = "general";
      if (shownCategory) categoryNodes(shownCategory, body);
      else generalNodes(body);
    }
  }

  function renderScreen(scrollTo) {
    if (!screen) return;
    if (composing) return;
    if (holding) {
      pending = true;
      return;
    }
    pending = false;
    screen.classList.toggle("m-shut", !opened);
    renderDialog();
    if (!opened) return;
    var active = document.activeElement;
    var key = active && panel.contains(active) ? active.getAttribute("data-k") : null;
    var caret = active && active.tagName === "INPUT" && active.type === "search" ? active.selectionStart : null;
    var old = bodyNode();
    var scroll = scrollTo !== undefined ? scrollTo : old ? old.scrollTop : 0;
    panel.textContent = "";
    var content = el("div", "OptionsPanel-content");
    var tabsNode = el("div", "Tabs Tabs-vertical");
    var section = el("section", "Tab active m-tab");
    var top = el("div", "m-top");
    var body = el("div", "m-body");
    section.appendChild(top);
    section.appendChild(body);
    tabsNode.appendChild(state ? navNode() : el("nav", "Tab-nav"));
    tabsNode.appendChild(section);
    content.appendChild(tabsNode);
    panel.appendChild(content);
    var foot = panel.appendChild(footNode());
    if (foot.scrollWidth > foot.clientWidth + 1) foot.classList.add("m-tight");
    topNodes(top);
    if (state) mainNodes(body);
    alignWords(body);
    body.scrollTop = scroll;
    if (!dialog && key && focusKey(key) && caret !== null) document.activeElement.setSelectionRange(caret, caret);
  }

  function alignWords(body) {
    var cells = body.querySelectorAll(".m-mode .m-col");
    var widest = [];
    var i;
    for (i = 0; i < cells.length; i++) {
      var column = +cells[i].getAttribute("data-col");
      widest[column] = Math.max(widest[column] || 0, cells[i].getBoundingClientRect().width);
    }
    for (i = 0; i < cells.length; i++) cells[i].style.width = Math.ceil(widest[+cells[i].getAttribute("data-col")]) + "px";
  }

  function renderDialog() {
    layer.textContent = "";
    if (!dialog) return;
    var effect = el("div", "dialogModalEffect");
    var box = el("div", "dialogBox");
    box.setAttribute("role", "alertdialog");
    box.appendChild(el("div", "dialogTitle", t("resetTitle")));
    box.appendChild(el("div", "dialogBody", t("resetBody")));
    var buttons = el("div", "dialogButtons");
    buttons.appendChild(gameButton("dialogLeftButton", t("resetConfirm"), null, "dialog.ok", function () {
      closeDialog();
      act("reset");
    }));
    buttons.appendChild(gameButton("dialogRightButton", t("cancel"), null, "dialog.cancel", closeDialog));
    box.appendChild(buttons);
    effect.appendChild(box);
    layer.appendChild(effect);
  }

  function openDialog() {
    build();
    if (dialog) return;
    dialog = true;
    if (!opened) returnFocus = document.activeElement;
    if (screen.parentNode !== document.body) document.body.appendChild(screen);
    screen.style.display = "block";
    renderScreen();
    focusKey("dialog.cancel");
  }

  function closeDialog() {
    if (!dialog) return;
    dialog = false;
    renderScreen();
    if (opened) focusKey("reset");
    else {
      screen.style.display = "none";
      restoreFocus();
    }
  }

  function build() {
    if (screen) return;
    style();
    screen = el("div");
    screen.id = "malco-screen";
    screen.setAttribute("role", "dialog");
    screen.setAttribute("aria-label", "Malco");
    panel = el("div", "OptionsPanel");
    layer = el("div", "m-layer");
    screen.appendChild(panel);
    screen.appendChild(layer);
    screen.addEventListener("mousedown", function () { holding = true; });
    window.addEventListener("mouseup", function () {
      if (!holding) return;
      holding = false;
      if (pending) setTimeout(function () { if (pending) renderScreen(); }, 0);
    }, true);
    window.addEventListener("resize", function () { if (opened) renderScreen(); });
  }

  function openScreen() {
    if (opened) return;
    build();
    opened = true;
    if (!dialog) returnFocus = document.activeElement;
    if (screen.parentNode !== document.body) document.body.appendChild(screen);
    screen.style.display = "block";
    document.body.classList.add("malco-open");
    notify(true);
    renderScreen(0);
    focusKey("nav." + view.cat);
    load(false).catch(ignore);
    loadIcons();
    poll();
  }

  function restoreFocus() {
    var again = pane && shown ? pane.querySelector(".m-open") : null;
    if (again) again.focus();
    else if (returnFocus && returnFocus.focus) returnFocus.focus();
  }

  function closeScreen() {
    if (!opened) return;
    var back = requested;
    opened = false;
    requested = false;
    dialog = false;
    view.query = "";
    view.open = null;
    screen.style.display = "none";
    document.body.classList.remove("malco-open");
    notify(false);
    if (pane && shown) renderPane();
    restoreFocus();
    poll();
    // A screen opened by Malco's own request goes back to where it was opened from; callers that close the settings themselves do so in this same turn.
    if (back) setTimeout(function () {
      if (optionsOk()) closeOptions();
    }, 0);
  }

  function paneButton(className, text, key, dataKey, onPress, disabled) {
    var group = el("div", "OptionsPane-form-group");
    group.appendChild(gameButton(className, text, key, dataKey, onPress, disabled, function () { nudge(pane); }));
    return group;
  }

  function renderPane() {
    var focused = document.activeElement && pane.contains(document.activeElement) ? document.activeElement.getAttribute("data-k") : null;
    pane.textContent = "";
    var root = el("div", "OptionsPane m-pane");
    var row = el("div", "OptionsPane-row");
    var column = el("div", "OptionsPane-column");
    column.appendChild(el("h3", null, t("title")));
    column.appendChild(el("div", "OptionsPane-description m-status" + (failures ? " m-alert" : ""), failures ? offline() : state ? state.status : ""));
    var disabled = !state || failures > 0;
    column.appendChild(checkRow(state ? state.hud.value : false, t("hudVisible"), "hud", function (value) {
      send({ kind: "hud-visible", value: value });
    }, disabled, t("hudVisibleHint")));
    if (state) {
      column.appendChild(radios(t("paneLanguage"), state.language.choices, state.language.value, "language", function (value) {
        send({ kind: "language", value: value });
      }, disabled));
    }
    column.appendChild(paneButton("m-open", t("open"), paneKeys().open, "open", openScreen, false));
    var edit = editAction();
    if (edit) {
      var editGroup = paneButton(null, edit.label, paneKeys().edit, "edit", function () { run(edit); }, disabled || !!edit.disabled);
      if (edit.disabled) editGroup.appendChild(el("div", "OptionsPane-description m-reason", edit.disabled));
      column.appendChild(editGroup);
    }
    row.appendChild(column);
    root.appendChild(row);
    pane.appendChild(root);
    if (focused) {
      var nodes = pane.querySelectorAll("[data-k]");
      for (var i = 0; i < nodes.length; i++) if (nodes[i].getAttribute("data-k") === focused) nodes[i].focus();
    }
  }

  function show(value) {
    if (value === shown) return;
    shown = value;
    document.body.classList.toggle("malco-on", shown);
    if (shown) {
      nativeActive = nav.querySelector(".Tab-label.active:not(#malco-tab)");
      if (nativeActive) nativeActive.classList.remove("active");
      tab.classList.add("active");
      renderPane();
      load(false).catch(ignore);
    } else {
      tab.classList.remove("active");
      if (nativeActive && !nav.querySelector(".Tab-label.active")) nativeActive.classList.add("active");
    }
    poll();
  }

  function poll() {
    clearTimeout(refreshTimer);
    refreshTimer = 0;
    if (!shown && !opened) return;
    refreshTimer = setTimeout(function () {
      refreshTimer = 0;
      load(false).catch(ignore).then(poll);
    }, Math.min(30000, 3000 * (1 + failures)));
  }

  function attach() {
    var found = document.querySelector("#root .Tabs nav.Tab-nav") || document.querySelector(".Tabs nav.Tab-nav");
    if (!found || screen && screen.contains(found)) return false;
    nav = found;
    tabs = nav.parentNode;
    if (!tab) {
      tab = el("label", "Tab-label");
      tab.id = "malco-tab";
      label();
      tab.addEventListener("click", function () { show(true); });
      pane = el("section", "Tab active");
      pane.id = "malco-pane";
    }
    var fill = nav.querySelector(".Tab-nav-fill");
    if (tab.parentNode !== nav) nav.appendChild(tab);
    if (fill && fill.nextSibling) nav.appendChild(fill);
    if (pane.parentNode !== tabs || tabs.lastChild !== pane) tabs.appendChild(pane);
    if (screen && (opened || dialog) && screen.parentNode !== document.body) document.body.appendChild(screen);
    return true;
  }

  function hotkeys() {
    var keys = [];
    var labels = nav.querySelectorAll(".Tab-label:not(#malco-tab) .quickLinkHighlight");
    for (var i = 0; i < labels.length; i++) keys.push(labels[i].textContent.toUpperCase());
    return keys;
  }

  function typesText(target) {
    return !!(target && target.closest && target.closest("input:not([type=range]),textarea,select,[contenteditable]:not([contenteditable=false]),[role=textbox]"));
  }

  function escape(target) {
    if (dialog) closeDialog();
    else if (view.query || typesText(target)) {
      var had = !!view.query;
      view.query = "";
      composing = false;
      if (had) renderScreen(view.open ? 0 : view.scrolls[view.cat] || 0);
      focusKey(view.open ? "back" : "nav." + view.cat);
      if (typesText(document.activeElement)) document.activeElement.blur();
    } else if (view.open) closeFeature();
    else closeScreen();
  }

  function paneKeys() {
    var edit = editAction();
    return { open: t("hotkey").toUpperCase(), edit: edit ? hotkeyOf(edit) : "" };
  }

  function isToggle(event) {
    return event.keyCode === 119 && event.ctrlKey && event.shiftKey && !event.altKey;
  }

  function stepIn(event, selector, within) {
    var by = event.keyCode === 37 || event.keyCode === 38 ? -1 : event.keyCode === 39 || event.keyCode === 40 ? 1 : 0;
    var item = by && event.target.closest && event.target.closest(selector);
    if (!item) return false;
    event.preventDefault();
    var all = Array.prototype.slice.call(item.parentNode.querySelectorAll(selector));
    var next = all[(all.indexOf(item) + by + all.length) % all.length];
    next.focus();
    if (within) next.click();
    return true;
  }

  function onScreenKey(event) {
    event.stopImmediatePropagation();
    if (event.keyCode === 27) event.preventDefault();
    if (event.type !== "keydown") return;
    if (event.keyCode === 27) escape(event.target);
    else if (isToggle(event)) {
      event.preventDefault();
      if (dialog) closeDialog();
      if (opened) {
        closeScreen();
        closeOptions();
      }
    } else if (opened && !dialog && (event.ctrlKey || event.metaKey) && !event.altKey && event.keyCode === 70) {
      event.preventDefault();
      focusKey("search");
    } else if (typesText(event.target) || dialog) {
      return;
    } else if (opened && !event.ctrlKey && !event.altKey && !event.metaKey && letter(event) && screenHotkey(letter(event))) {
      event.preventDefault();
    } else if (!stepIn(event, ".m-navitem", true)) stepIn(event, ".radio", true);
  }

  function onKey(event) {
    if (event.type === "keydown" && !event.ctrlKey && !event.altKey) document.documentElement.classList.add("malco-keys");
    if (opened || dialog) {
      onScreenKey(event);
      return;
    }
    if (!nav) return;
    if (isToggle(event)) {
      event.preventDefault();
      event.stopImmediatePropagation();
      if (event.type === "keydown") {
        show(true);
        openScreen();
      }
      return;
    }
    if (event.ctrlKey || event.altKey || event.metaKey) return;
    if (typesText(event.target)) return;
    if (event.type !== "keydown") return;
    var key = letter(event);
    if (!key) return;
    var mine = paneKeys();
    if (key === mine.open) {
      event.preventDefault();
      event.stopImmediatePropagation();
      if (shown) openScreen();
      else show(true);
      return;
    }
    if (!shown) return;
    if (hotkeys().indexOf(key) >= 0) {
      show(false);
      return;
    }
    if (key === mine.edit) {
      event.preventDefault();
      event.stopImmediatePropagation();
      var edit = editAction();
      if (edit && !edit.disabled && !failures) run(edit);
      else nudge(pane);
      return;
    }
    var restore = document.querySelector("#root .OptionsPanel-nav--bottom .float-left .Button .quickLinkHighlight");
    var ok = document.querySelector("#root .OptionsPanel-nav--bottom .float-right .Button .quickLinkHighlight");
    if (ok && ok.textContent.toUpperCase() === key) return;
    event.preventDefault();
    event.stopImmediatePropagation();
    if (restore && restore.textContent.toUpperCase() === key) openDialog();
  }

  function onClick(event) {
    if (!shown || opened || dialog || !nav || !event.target.closest) return;
    var target = event.target.closest(".Tab-label");
    if (target && target !== tab && nav.contains(target)) {
      show(false);
      return;
    }
    if (event.target.closest("#root .OptionsPanel-nav--bottom .float-left .Button")) {
      event.preventDefault();
      event.stopImmediatePropagation();
      openDialog();
    }
  }

  function onFocus(event) {
    if (!(opened || dialog) || screen.contains(event.target) && (!dialog || layer.contains(event.target))) return;
    if (dialog) focusKey("dialog.cancel");
    else focusKey("nav." + view.cat) || focusKey("close");
  }

  function mine(node) {
    return !!node && (screen && screen.contains(node) || pane && pane.contains(node) || node === tab);
  }

  function soundTarget(node) {
    var hit = node && node.closest ? node.closest(".Tab-label,.Button") : null;
    return hit && mine(hit) && !hit.disabled && !hit.classList.contains("disabled") && !hit.classList.contains("Tab-title") ? hit : null;
  }

  function onOver(event) {
    var hit = soundTarget(event.target);
    if (hit && !(event.relatedTarget && hit.contains(event.relatedTarget))) sound("GLUSND_MOUSE_OVER");
  }

  function onDown(event) {
    document.documentElement.classList.remove("malco-keys");
    if (soundTarget(event.target)) sound("GLUSND_MOUSE_DOWN");
  }

  var css =
    "#malco-tab.malco-offline{opacity:.5}" +
    "body.malco-on #root .Tabs>section.Tab:not(#malco-pane){display:none}" +
    "body.malco-open #root{visibility:hidden}" +
    "#malco-pane{display:none}" +
    "body.malco-on #malco-pane{display:block}" +
    "#malco-pane,#malco-screen{font-size:20px}" +
    "@media (max-width:640px){#malco-pane,#malco-screen{font-size:10px}}" +
    "@media (min-width:1600px){#malco-pane,#malco-screen{font-size:40px}}" +
    "#malco-pane .OptionsPane-row{height:auto;overflow:visible}" +
    "#malco-pane .m-pane{word-break:keep-all}" +
    "#malco-pane .m-status,#malco-screen .m-status{margin:0 0 .8em}" +
    "#malco-pane .m-alert,#malco-screen .m-alert{color:#f2d008}" +
    "#malco-pane .CheckboxContainer,#malco-screen .CheckboxContainer{position:relative;cursor:pointer;outline:none}" +
    "#malco-pane .CheckboxTooltipQuestionMark{align-self:flex-start}" +
    "#malco-pane .ToolTip{left:0;top:100%;margin-top:.4em;width:-webkit-max-content;width:max-content;max-width:15em}" +
    "#malco-pane .radio,#malco-screen .radio{cursor:pointer}" +
    "#malco-pane .m-reason{margin-top:.3em}" +
    "#malco-pane .OptionsPane-label:not(.disabled),#malco-screen .OptionsPane-label:not(.disabled){color:#fff}" +
    "#malco-pane .radioButtonForm label,#malco-screen .radioButtonForm label{color:#fff}" +
    "#malco-pane .OptionsPane-form-group .OptionsPane-label,#malco-screen .OptionsPane-form-group .OptionsPane-label," +
    "#malco-pane .OptionsPane-form-group .radioButtonForm .radio label,#malco-screen .OptionsPane-form-group .radioButtonForm .radio label," +
    "#malco-pane .OptionsPane-checkboxComponent .CheckboxLabel,#malco-screen .OptionsPane-form-group .OptionsPaneRange-label{font-size:1em}" +
    "#malco-pane .radio input:checked+label,#malco-screen .radio input:checked+label{color:#b4fc74}" +
    "#malco-pane .radioButtonForm.disabled label,#malco-screen .radioButtonForm.disabled label{color:gray}" +
    "#malco-pane .Button.disabled .quickLinkHighlight,#malco-screen .Button.disabled .quickLinkHighlight{color:inherit}" +
    "#malco-pane :focus,#malco-screen :focus{outline:none}" +
    ".malco-keys #malco-pane :focus,.malco-keys #malco-screen :focus{outline:.1em solid #fc1000;outline-offset:.15em}" +
    ".malco-keys #malco-screen .m-search:focus,.malco-keys #malco-screen .m-navitem:focus{outline:none}" +
    "#malco-screen{display:none;position:fixed;left:0;top:0;right:0;bottom:0;z-index:2147483000;cursor:default;-webkit-user-select:none;" +
    "line-height:normal;text-align:left;word-break:keep-all;overflow-wrap:break-word}" +
    "#malco-screen.m-shut .OptionsPanel{display:none}" +
    "#malco-screen .OptionsPanel{position:absolute;left:0;top:0}" +
    "#malco-screen button:not(.Button){-webkit-appearance:none;margin:0;padding:0;border:0;border-radius:0;background:none;font:inherit;color:inherit;" +
    "text-align:inherit;text-shadow:inherit;cursor:pointer}" +
    "#malco-screen .m-tab{display:flex;flex-direction:column;min-width:0;min-height:0}" +
    "#malco-screen .m-top,#malco-screen .m-page-head,#malco-screen .m-body{position:relative;z-index:2}" +
    "#malco-screen .m-top{display:flex;align-items:center;flex-shrink:0;height:3.2em}" +
    "#malco-screen .m-top .m-status{flex:1 1 auto;min-width:0;margin:0 1em 0 0;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}" +
    "#malco-screen .m-update{margin-left:.8em;color:#b4fc74}" +
    "#malco-screen .m-find{flex:0 1 20em;min-width:10em}" +
    "#malco-screen .m-search{display:block;width:100%;margin:0;padding:.2em .5em;font:inherit;line-height:1.25;color:#a2b1f5;" +
    "background:rgba(0,0,0,.9);border:.125em solid #6c0000;border-radius:.25em;outline:none;text-shadow:none;-webkit-user-select:text;cursor:text;" +
    "transition:border-color .2s ease-in-out}" +
    "#malco-screen .m-search:hover{border-color:#d60e00}" +
    "#malco-screen .m-search:focus{border-color:#fc1000}" +
    "#malco-screen .m-search::-webkit-input-placeholder{color:#5d6690}" +
    "#malco-screen .m-search::-webkit-search-cancel-button{-webkit-appearance:none}" +
    "#malco-screen .m-body{flex:1 1 auto;min-height:0;overflow-x:hidden;overflow-y:auto;padding-right:.5em}" +
    "#malco-screen .m-body h3{margin:0 0 .5em}" +
    "#malco-screen .m-feature{display:flex;align-items:flex-start}" +
    "#malco-screen .m-feature>.CheckboxContainer{flex-shrink:0;margin-top:.1em}" +
    "#malco-screen .m-box-slot{display:block;flex-shrink:0;width:1.4em}" +
    "#malco-screen .m-feature.m-has-shot{align-items:center}" +
    "#malco-screen .m-feature.m-has-shot>.CheckboxContainer{margin-top:0}" +
    "#malco-screen .m-shot{display:block;flex:0 0 auto;width:10em;height:auto;margin-right:.9em}" +
    "#malco-screen .m-text{display:flex;align-items:center;flex:1 1 auto;min-width:0;cursor:pointer}" +
    "#malco-screen .m-words{display:block;flex:1 1 auto;min-width:0}" +
    "#malco-screen .m-name{display:block;color:#fff;transition:color .2s ease-out}" +
    "#malco-screen .m-desc{display:block;margin-top:.1em;line-height:1.35}" +
    "#malco-screen .m-line{display:block}" +
    "#malco-screen .m-word{white-space:nowrap}" +
    "#malco-screen .m-chevron{display:block;flex-shrink:0;margin-left:.6em;font-size:1.3em;line-height:1;color:#4cc428;transition:color .2s ease-out}" +
    "#malco-screen .m-text:hover .m-name,#malco-screen .m-text:hover .m-chevron{color:#b4fc74}" +
    "#malco-screen .Button.m-small{min-width:0;padding:.3em .6em;font-size:.8em;line-height:1}" +
    "#malco-screen .m-page-head{display:flex;align-items:center;flex-shrink:0;margin:0 0 .8em}" +
    "#malco-screen .Button.m-back{flex-shrink:0;min-width:0;padding:.4em 1em;margin-right:1.4em}" +
    "#malco-screen h3.m-page-title{margin:0}" +
    "#malco-screen .m-page-title{align-items:center;min-width:0}" +
    "#malco-screen .m-page-title .CheckboxLabel{margin:0;font-size:1em;color:#fff}" +
    "#malco-screen .m-lead{margin:0 0 .8em;line-height:1.35}" +
    "#malco-screen .m-options.m-off>*{opacity:.5}" +
    "#malco-screen .m-options .sliderHolder{margin-left:.6em;margin-right:.6em}" +
    "#malco-screen .m-block{margin-top:1em}" +
    "#malco-screen .m-block-head{display:flex;align-items:center;flex-wrap:wrap;margin-bottom:.3em}" +
    "#malco-screen .m-block-head h3{flex:1 1 auto;margin:0 1em .2em 0}" +
    "#malco-screen .m-block-head .radioButtonForm .radio:last-child{margin-right:0}" +
    "#malco-screen .m-section{margin-top:.8em}" +
    "#malco-screen .m-section-head{display:flex;align-items:center;min-height:1.8em;margin-bottom:.3em;border-bottom:.1em solid #331f1f}" +
    "#malco-screen .m-heading{display:block;flex:1 1 auto;min-width:0;color:#fff}" +
    "#malco-screen .m-count{margin-left:.5em;color:#a2b1f5;font-size:.8em}" +
    "#malco-screen .m-section-head .CheckboxContainer.m-heading{display:flex;align-items:center}" +
    "#malco-screen .m-section-head .m-heading .CheckboxLabel{margin:0;font-size:1em;color:#fff}" +
    "#malco-screen .m-off-note{flex-shrink:0;margin-left:1em;color:#a2b1f5;white-space:nowrap}" +
    "#malco-screen .m-packs{display:flex;flex-wrap:wrap;align-items:flex-start;margin-right:-1em}" +
    "#malco-screen .m-pack{box-sizing:border-box;min-width:0;padding:0 1em .4em 0}" +
    "#malco-screen .m-group-head{display:flex;align-items:center;min-height:1.6em;margin-bottom:.2em}" +
    "#malco-screen .m-group-title{display:block;flex:1 1 auto;min-width:0;color:#a2b1f5;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}" +
    "#malco-screen .m-grid{display:flex;flex-wrap:wrap;margin-right:-1em}" +
    "#malco-screen .m-tile{box-sizing:border-box;align-items:center;min-width:0;padding:.12em 1em .12em 0}" +
    "#malco-screen .m-tile .CheckboxLabel{margin:0;min-width:0;color:#fff;line-height:1.15}" +
    "#malco-screen .m-icon{display:block;flex-shrink:0;width:1.6em;height:1.6em;margin-right:.4em}" +
    "#malco-screen .m-tile[aria-checked=false] .m-icon{opacity:.4}" +
    "#malco-screen .m-icon-empty{box-sizing:border-box;border:.1em solid #331f1f;border-radius:.15em}" +
    "#malco-screen .m-note{margin:0 0 .4em}" +
    "#malco-screen .m-mode{display:flex;align-items:center;min-height:2.2em;padding:.15em 0}" +
    "#malco-screen .m-mode-name{display:flex;align-items:center;flex:0 1 9em;min-width:4em;margin-right:.6em;color:#fff}" +
    "#malco-screen .m-mode-label{display:block;min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}" +
    "#malco-screen .m-picks{display:flex;align-items:center;flex:none;font-size:.9em}" +
    "#malco-screen .m-mode .m-pick,#malco-screen .m-mode .m-slot{flex:none;align-items:center;margin-right:.4em}" +
    "#malco-screen .m-picks>:last-child{margin-right:0}" +
    "#malco-screen .m-mode .radioButtonForm .radio{margin-right:0}" +
    "#malco-screen .m-mode .radioVisual,#malco-screen .m-mode .Checkbox{flex:none;margin-right:.3em}" +
    "#malco-screen .m-mode .m-col label,#malco-screen .m-mode .CheckboxLabel{margin:0;font-size:1em;color:#fff;white-space:nowrap}" +
    "#malco-screen .m-mode .CheckboxContainer[aria-checked=true] .CheckboxLabel{color:#b4fc74}" +
    "#malco-screen .m-mode .m-slot{visibility:hidden}" +
    "#malco-screen .m-mode .m-pick .m-icon,#malco-screen .m-mode .m-slot .m-icon{margin:0;opacity:.5}" +
    "#malco-screen .m-mode .m-pick[aria-checked=true] .m-icon,#malco-screen .m-mode .m-pick:hover .m-icon{opacity:1}" +
    "#malco-screen .m-mode-caption{display:block;flex:1 1 0;min-width:0;color:#b4fc74;font-size:.8em;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}" +
    "#malco-screen .m-mode-caption.m-preview{color:#a2b1f5;overflow:visible;text-overflow:clip}" +
    "#malco-screen .m-tip{position:relative;z-index:1;display:inline-block;padding:0 .2em;background:#000;pointer-events:none}" +
    "#malco-screen .m-empty{margin:1em 0}" +
    "#malco-screen .m-reset{margin-top:1.6em}" +
    "#malco-screen .m-reset .m-desc{margin-top:.4em}" +
    "#malco-screen .m-tight .Button{min-width:0}" +
    "#malco-screen .OptionsPanel-nav--bottom{display:flex;align-items:center}" +
    "#malco-screen .OptionsPanel-nav--bottom>.Button-group{flex-shrink:0}" +
    "#malco-screen .m-reason{flex:1 1 auto;min-width:0;margin:0 1em;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}" +
    "#malco-screen .OptionsPanel-nav--bottom>.float-right{margin-left:auto}";

  function style() {
    if (document.getElementById("malco-style")) return;
    var sheet = el("style");
    sheet.id = "malco-style";
    sheet.textContent = css;
    document.head.appendChild(sheet);
  }

  function start() {
    if (!attach()) return false;
    style();
    window.addEventListener("keydown", onKey, true);
    window.addEventListener("keyup", onKey, true);
    window.addEventListener("keypress", onKey, true);
    document.addEventListener("focusin", onFocus, true);
    document.addEventListener("click", onClick, true);
    document.addEventListener("mouseover", onOver, true);
    document.addEventListener("mousedown", onDown, true);
    new MutationObserver(function () {
      if (document.documentElement.contains(nav) && tab.parentNode === nav && tabs.lastChild === pane) return;
      if (!attach()) report("the settings screen lost its tab list");
    }).observe(document.getElementById("root") || document.body, { childList: true, subtree: true });
    load(true).catch(function (error) { report("state failed: " + error.message); });
    return true;
  }

  window.addEventListener("error", function (event) {
    if (script && event.filename === script.src) report("script error: " + event.message + " @" + event.lineno);
  });

  var tries = 0;
  (function wait() {
    try {
      if (start()) return;
    } catch (error) {
      report("tab failed: " + error.message);
      return;
    }
    if (++tries < 100) setTimeout(wait, 100);
    else report("the settings screen has no tab list");
  })();
})();
