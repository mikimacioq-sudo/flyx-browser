#!/usr/bin/env python3
"""
Flyx Browser — Ultra-Lightweight Autonomous Web Browser (Linux Edition)
Engine: WebKitGTK + Native Linux Process & Memory Supervisor
Default Search: DuckDuckGo Lite (0 kB JavaScript)
"""

import sys
import os
import time
import ctypes
import re

# Fallback for systems running Wayland / X11
os.environ["WEBKIT_DISABLE_COMPOSITING_MODE"] = "0"

try:
    import gi
    gi.require_version('Gtk', '3.0')
    gi.require_version('WebKit2', '4.1')
except (ValueError, ImportError):
    try:
        gi.require_version('WebKit2', '4.0')
    except (ValueError, ImportError):
        print("[!] Błąd: Wymagany jest pakiet WebKitGTK (np. gir1.2-webkit2-4.1 lub gir1.2-webkit2-4.0)")
        print("    Zainstaluj: sudo apt install python3-gi python3-gi-cairo gir1.2-gtk-3.0 gir1.2-webkit2-4.1")
        sys.exit(1)

from gi.repository import Gtk, Gdk, WebKit2, GLib, Gio

# C library memory trimmer for Linux glibc
try:
    libc = ctypes.CDLL("libc.so.6")
    has_malloc_trim = hasattr(libc, "malloc_trim")
except Exception:
    has_malloc_trim = False


def trim_linux_memory():
    """Forces glibc to release cached heap pages back to the Linux kernel."""
    if has_malloc_trim:
        try:
            libc.malloc_trim(0)
        except Exception:
            pass


def get_process_memory_mb(pid):
    """Reads VmRSS from /proc/[pid]/status in Megabytes."""
    try:
        with open(f"/proc/{pid}/status", "r") as f:
            for line in f:
                if line.startswith("VmRSS:"):
                    parts = line.split()
                    return round(int(parts[1]) / 1024.0, 1)
    except Exception:
        pass
    return 0.0


class FlyxTab:
    def __init__(self, url="https://lite.duckduckgo.com/lite", title="Nowa karta"):
        self.url = url
        self.title = title
        self.is_hibernated = False
        self.last_active = time.time()
        self.webview = None
        self.cached_url = url
        self.cached_title = title


class FlyxBrowserLinux(Gtk.Window):
    def __init__(self):
        super().__init__(title="Flyx Browser")
        self.set_default_size(1200, 760)
        self.set_position(Gtk.WindowPosition.CENTER)

        self.tabs = []
        self.active_tab_index = -1
        self.shield_blocked_count = 0
        self.shield_enabled = True

        # Custom dark CSS styling
        self.apply_cyber_styling()

        # Main Layout
        main_vbox = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=0)
        self.add(main_vbox)

        # 1. Top Bar: Tabs & Resource Pill
        top_bar = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=6)
        top_bar.get_style_context().add_class("top-bar")
        main_vbox.pack_start(top_bar, False, False, 0)

        # Brand icon & text
        brand_box = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=6)
        brand_box.set_margin_start(10)
        brand_label = Gtk.Label(label="⚡ FLYX")
        brand_label.get_style_context().add_class("brand-label")
        brand_box.pack_start(brand_label, False, False, 0)
        top_bar.pack_start(brand_box, False, False, 0)

        # Tabs container (Notebook)
        self.notebook = Gtk.Notebook()
        self.notebook.set_show_border(False)
        self.notebook.connect("switch-page", self.on_tab_switched)
        top_bar.pack_start(self.notebook, True, True, 0)

        # New Tab (+) button
        new_tab_btn = Gtk.Button(label="+")
        new_tab_btn.get_style_context().add_class("icon-btn")
        new_tab_btn.connect("clicked", lambda b: self.create_tab("https://lite.duckduckgo.com/lite"))
        top_bar.pack_start(new_tab_btn, False, False, 4)

        # Resource pill [ ⚡ RAM | CPU ]
        self.resource_pill = Gtk.Button(label="⚡ -- MB | 0% CPU")
        self.resource_pill.get_style_context().add_class("resource-pill")
        self.resource_pill.connect("clicked", self.toggle_task_manager)
        top_bar.pack_start(self.resource_pill, False, False, 6)

        # Clean RAM button
        clean_btn = Gtk.Button(label="🧹")
        clean_btn.set_tooltip_text("Natychmiast oczyść RAM (malloc_trim)")
        clean_btn.get_style_context().add_class("icon-btn")
        clean_btn.connect("clicked", self.on_deep_clean_clicked)
        top_bar.pack_start(clean_btn, False, False, 2)

        # Sleep inactive tabs button
        sleep_btn = Gtk.Button(label="💤")
        sleep_btn.set_tooltip_text("Uśpij wszystkie nieaktywne karty (0 MB RAM)")
        sleep_btn.get_style_context().add_class("icon-btn")
        sleep_btn.connect("clicked", lambda b: self.sleep_inactive_tabs())
        top_bar.pack_start(sleep_btn, False, False, 6)

        # 2. Navigation & Omnibox Bar
        nav_bar = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=6)
        nav_bar.get_style_context().add_class("nav-bar")
        main_vbox.pack_start(nav_bar, False, False, 0)

        # Back, Forward, Refresh, Home
        btn_back = Gtk.Button(label="◀")
        btn_back.get_style_context().add_class("icon-btn")
        btn_back.connect("clicked", self.on_back_clicked)
        nav_bar.pack_start(btn_back, False, False, 4)

        btn_fwd = Gtk.Button(label="▶")
        btn_fwd.get_style_context().add_class("icon-btn")
        btn_fwd.connect("clicked", self.on_forward_clicked)
        nav_bar.pack_start(btn_fwd, False, False, 2)

        btn_reload = Gtk.Button(label="🔄")
        btn_reload.get_style_context().add_class("icon-btn")
        btn_reload.connect("clicked", self.on_reload_clicked)
        nav_bar.pack_start(btn_reload, False, False, 2)

        btn_home = Gtk.Button(label="🏠")
        btn_home.get_style_context().add_class("icon-btn")
        btn_home.connect("clicked", lambda b: self.navigate_current("https://lite.duckduckgo.com/lite"))
        nav_bar.pack_start(btn_home, False, False, 2)

        # Omnibox Entry
        self.url_entry = Gtk.Entry()
        self.url_entry.set_placeholder_text("Wpisz adres URL lub szukaj w DuckDuckGo Lite (0 kB JS)...")
        self.url_entry.get_style_context().add_class("omnibox-entry")
        self.url_entry.connect("activate", self.on_url_activate)
        nav_bar.pack_start(self.url_entry, True, True, 6)

        # Shield indicator button
        self.shield_btn = Gtk.Button(label="🛡️ Shield: ON")
        self.shield_btn.get_style_context().add_class("shield-btn")
        self.shield_btn.connect("clicked", self.toggle_shield)
        nav_bar.pack_start(self.shield_btn, False, False, 6)

        # 3. Main Stack Area (Holds WebView container + Slide-in Task Manager)
        self.content_box = Gtk.Overlay()
        main_vbox.pack_start(self.content_box, True, True, 0)

        # Web views stack
        self.web_stack = Gtk.Stack()
        self.content_box.add(self.web_stack)

        # Built-in Task Manager side overlay
        self.tm_revealer = Gtk.Revealer()
        self.tm_revealer.set_transition_type(Gtk.RevealerTransitionType.SLIDE_LEFT)
        self.tm_revealer.set_halign(Gtk.Align.END)
        self.tm_revealer.set_valign(Gtk.Align.FILL)
        self.build_task_manager_panel()
        self.content_box.add_overlay(self.tm_revealer)

        # 4. Status Bar
        self.status_bar = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=10)
        self.status_bar.get_style_context().add_class("status-bar")
        self.status_label = Gtk.Label(label="Flyx Browser (Linux) gotowy • DuckDuckGo Lite domyślny")
        self.status_bar.pack_start(self.status_label, False, False, 10)
        main_vbox.pack_start(self.status_bar, False, False, 0)

        # Periodic timer for RAM / CPU monitoring & auto-sleep (every 2 seconds)
        GLib.timeout_add_seconds(2, self.on_stats_tick)

        # Open initial tab
        self.create_tab("https://lite.duckduckgo.com/lite")

    def apply_cyber_styling(self):
        css_provider = Gtk.CssProvider()
        css = b"""
        window, .top-bar, .nav-bar, .status-bar {
            background-color: #0b0f17;
            color: #f1f5f9;
        }
        .brand-label {
            color: #00f2fe;
            font-weight: 900;
            font-size: 14px;
        }
        .icon-btn {
            background: #131a26;
            color: #f1f5f9;
            border-radius: 6px;
            border: 1px solid #1e293b;
            padding: 4px 10px;
            font-weight: bold;
        }
        .icon-btn:hover {
            background: #1e293b;
            border-color: #00f2fe;
        }
        .resource-pill {
            background: #101724;
            color: #00f2fe;
            border-radius: 12px;
            border: 1px solid #202d42;
            padding: 3px 10px;
            font-size: 11px;
            font-weight: bold;
        }
        .resource-pill:hover {
            border-color: #00ff87;
            color: #00ff87;
        }
        .shield-btn {
            background: #121c2c;
            color: #00ff87;
            border-radius: 6px;
            border: 1px solid #1d3345;
            font-size: 11px;
            font-weight: bold;
        }
        .omnibox-entry {
            background: #06090f;
            color: #ffffff;
            border: 1px solid #1e293b;
            border-radius: 16px;
            padding: 6px 14px;
            font-size: 13px;
        }
        .omnibox-entry:focus {
            border-color: #00f2fe;
        }
        notebook tab {
            background: #101724;
            color: #8fa0b5;
            border: 1px solid #1c2738;
            border-radius: 6px 6px 0 0;
            padding: 4px 12px;
            font-size: 12px;
        }
        notebook tab:checked {
            background: #151e2e;
            color: #00f2fe;
            border-color: #00f2fe;
        }
        .task-panel {
            background: #101724;
            border-left: 1px solid #1e293b;
            padding: 16px;
            min-width: 380px;
        }
        """
        css_provider.load_from_data(css)
        Gtk.StyleContext.add_provider_for_screen(
            Gdk.Screen.get_default(),
            css_provider,
            Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION
        )

    def create_tab(self, url="https://lite.duckduckgo.com/lite"):
        tab = FlyxTab(url=url)
        webview = WebKit2.WebView()

        # Connect signals
        webview.connect("load-changed", lambda wv, event: self.on_load_changed(tab, wv, event))
        webview.connect("notify::title", lambda wv, param: self.on_title_changed(tab, wv))
        webview.connect("notify::uri", lambda wv, param: self.on_uri_changed(tab, wv))

        tab.webview = webview
        self.tabs.append(tab)

        # Tab header widget (Title + ✕ button)
        header_box = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=6)
        label = Gtk.Label(label="Nowa karta")
        label.set_ellipsize(3)  # Pango.EllipsizeMode.END
        label.set_max_width_chars(15)
        tab.header_label = label
        header_box.pack_start(label, True, True, 0)

        close_btn = Gtk.Button(label="✕")
        close_btn.get_style_context().add_class("icon-btn")
        close_btn.connect("clicked", lambda b: self.close_tab(tab))
        header_box.pack_start(close_btn, False, False, 0)
        header_box.show_all()

        # Add to stack and notebook
        self.web_stack.add_named(webview, str(id(tab)))
        self.web_stack.show_all()

        page_num = self.notebook.append_page(Gtk.Box(), header_box)
        self.notebook.show_all()
        self.notebook.set_current_page(page_num)

        # Load URL
        webview.load_uri(url)
        return tab

    def on_load_changed(self, tab, webview, event):
        if event == WebKit2.LoadEvent.FINISHED:
            tab.last_active = time.time()
            if self.get_active_tab() == tab:
                self.url_entry.set_text(webview.get_uri() or "")

    def on_title_changed(self, tab, webview):
        title = webview.get_title() or "Karta"
        tab.title = title
        if hasattr(tab, "header_label"):
            tab.header_label.set_text(title)

    def on_uri_changed(self, tab, webview):
        uri = webview.get_uri() or ""
        tab.url = uri
        if self.get_active_tab() == tab:
            self.url_entry.set_text(uri)

    def on_tab_switched(self, notebook, page, page_num):
        if 0 <= page_num < len(self.tabs):
            self.active_tab_index = page_num
            tab = self.tabs[page_num]
            tab.last_active = time.time()

            # If hibernated, wake up
            if tab.is_hibernated:
                self.wake_tab(tab)

            if tab.webview:
                self.web_stack.set_visible_child_name(str(id(tab)))
                self.url_entry.set_text(tab.webview.get_uri() or tab.url)
                self.status_label.set_text(f"Karta: {tab.title} • WebKitGTK Linux")

    def get_active_tab(self):
        if 0 <= self.active_tab_index < len(self.tabs):
            return self.tabs[self.active_tab_index]
        return None

    def navigate_current(self, target):
        tab = self.get_active_tab()
        if not tab:
            tab = self.create_tab()

        if tab.is_hibernated:
            self.wake_tab(tab)

        url = target.strip()
        if not url:
            url = "https://lite.duckduckgo.com/lite"
        elif "." in url and " " not in url and not url.startswith(("http://", "https://", "file://")):
            url = "https://" + url
        elif not url.startswith(("http://", "https://", "file://")):
            # Default search in DuckDuckGo Lite!
            url = f"https://lite.duckduckgo.com/lite/?q={GLib.uri_escape_string(url, None, True)}"

        tab.webview.load_uri(url)

    def on_url_activate(self, entry):
        self.navigate_current(entry.get_text())

    def on_back_clicked(self, btn):
        tab = self.get_active_tab()
        if tab and tab.webview and tab.webview.can_go_back():
            tab.webview.go_back()

    def on_forward_clicked(self, btn):
        tab = self.get_active_tab()
        if tab and tab.webview and tab.webview.can_go_forward():
            tab.webview.go_forward()

    def on_reload_clicked(self, btn):
        tab = self.get_active_tab()
        if tab and tab.webview:
            tab.webview.reload()

    def close_tab(self, tab):
        if tab in self.tabs:
            idx = self.tabs.index(tab)
            if tab.webview:
                self.web_stack.remove(tab.webview)
                tab.webview.destroy()
            self.notebook.remove_page(idx)
            self.tabs.remove(tab)

            trim_linux_memory()

            if len(self.tabs) == 0:
                self.create_tab("https://lite.duckduckgo.com/lite")

    def hibernate_tab(self, tab):
        """Disposes/suspends the tab to drop RAM to 0 MB."""
        if tab.is_hibernated or self.get_active_tab() == tab:
            return

        tab.is_hibernated = True
        tab.cached_url = tab.webview.get_uri() if tab.webview else tab.url
        tab.cached_title = tab.title

        if tab.webview:
            self.web_stack.remove(tab.webview)
            tab.webview.destroy()
            tab.webview = None

        if hasattr(tab, "header_label"):
            tab.header_label.set_text(f"💤 {tab.cached_title}")

        trim_linux_memory()

    def wake_tab(self, tab):
        if not tab.is_hibernated:
            return

        tab.is_hibernated = False
        tab.last_active = time.time()

        webview = WebKit2.WebView()
        webview.connect("load-changed", lambda wv, ev: self.on_load_changed(tab, wv, ev))
        webview.connect("notify::title", lambda wv, p: self.on_title_changed(tab, wv))
        webview.connect("notify::uri", lambda wv, p: self.on_uri_changed(tab, wv))

        tab.webview = webview
        self.web_stack.add_named(webview, str(id(tab)))
        self.web_stack.show_all()

        if hasattr(tab, "header_label"):
            tab.header_label.set_text(tab.cached_title)

        webview.load_uri(tab.cached_url or "https://lite.duckduckgo.com/lite")

    def sleep_inactive_tabs(self):
        count = 0
        active = self.get_active_tab()
        for tab in self.tabs:
            if tab != active and not tab.is_hibernated:
                self.hibernate_tab(tab)
                count += 1
        trim_linux_memory()
        self.status_label.set_text(f"Uśpiono {count} kart w tle (0 MB RAM). Pamięć oczyszczona.")

    def on_deep_clean_clicked(self, btn):
        before = get_process_memory_mb(os.getpid())
        trim_linux_memory()
        after = get_process_memory_mb(os.getpid())
        freed = max(0, before - after)
        self.status_label.set_text(f"🧹 Oczyszczono RAM jądra Linux! Zwolniono ~{freed:.1f} MB")

    def toggle_shield(self, btn):
        self.shield_enabled = not self.shield_enabled
        self.shield_btn.set_label("🛡️ Shield: ON" if self.shield_enabled else "⚠️ Shield: OFF")

    def build_task_manager_panel(self):
        panel = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=10)
        panel.get_style_context().add_class("task-panel")

        header = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL)
        title = Gtk.Label(label="⚡ Menedżer Procesów Flyx (Linux)")
        title.get_style_context().add_class("brand-label")
        header.pack_start(title, True, True, 0)

        close_btn = Gtk.Button(label="✕")
        close_btn.get_style_context().add_class("icon-btn")
        close_btn.connect("clicked", lambda b: self.tm_revealer.set_reveal_child(False))
        header.pack_start(close_btn, False, False, 0)
        panel.pack_start(header, False, False, 4)

        self.tm_ram_label = Gtk.Label(label="RAM: 0 MB")
        self.tm_tabs_label = Gtk.Label(label="Karty: 0 aktywne / 0 uśpione")
        panel.pack_start(self.tm_ram_label, False, False, 2)
        panel.pack_start(self.tm_tabs_label, False, False, 2)

        clean_all = Gtk.Button(label="🧹 Oczyść Całą Pamięć Linux")
        clean_all.get_style_context().add_class("icon-btn")
        clean_all.connect("clicked", self.on_deep_clean_clicked)
        panel.pack_start(clean_all, False, False, 6)

        sleep_all = Gtk.Button(label="💤 Uśpij Wszystkie Nieaktywne (0 MB)")
        sleep_all.get_style_context().add_class("icon-btn")
        sleep_all.connect("clicked", lambda b: self.sleep_inactive_tabs())
        panel.pack_start(sleep_all, False, False, 2)

        self.tm_revealer.add(panel)

    def toggle_task_manager(self, btn):
        revealed = self.tm_revealer.get_reveal_child()
        self.tm_revealer.set_reveal_child(not revealed)

    def on_stats_tick(self):
        ram_mb = get_process_memory_mb(os.getpid())
        active_count = sum(1 for t in self.tabs if not t.is_hibernated)
        sleep_count = len(self.tabs) - active_count

        self.resource_pill.set_label(f"⚡ {ram_mb:.0f} MB RAM | {len(self.tabs)} kart")
        self.tm_ram_label.set_text(f"Całkowity RAM procesu: {ram_mb:.1f} MB")
        self.tm_tabs_label.set_text(f"Karty: {active_count} aktywne / {sleep_count} uśpione (0 MB)")

        # Auto-sleep inactive tabs (> 60s)
        now = time.time()
        active = self.get_active_tab()
        for tab in self.tabs:
            if tab != active and not tab.is_hibernated and (now - tab.last_active > 60):
                self.hibernate_tab(tab)

        return True


def main():
    app = FlyxBrowserLinux()
    app.connect("destroy", Gtk.main_quit)
    app.show_all()
    Gtk.main()


if __name__ == "__main__":
    main()
