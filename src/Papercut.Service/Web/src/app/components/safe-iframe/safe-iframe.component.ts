import { Component, Input, Output, EventEmitter, AfterViewInit, ViewChild, ElementRef, OnChanges, SimpleChanges, OnDestroy, NgZone } from '@angular/core';

import { ToastNotificationService } from '../../services/toast-notification.service';
import { KeyboardShortcutService } from '../../services/keyboard-shortcut.service';
import { openInNewTab } from '../../utils/open-in-new-tab';

@Component({
  selector: 'app-safe-iframe',
  imports: [],
  template: `
    <iframe
      #safeIframe
      class="w-full border-none"
      [class]="cssClass"
      [style]="cssStyle"
      sandbox="allow-same-origin allow-popups allow-popups-to-escape-sandbox"
      frameborder="0"
      scrolling="auto">
    </iframe>
  `,
  styles: [`
    :host {
      display: block;
      width: 100%;
      height: 100%;
    }
    
    iframe {
      width: 100%;
      height: 100%;
    }
  `]
})
export class SafeIframeComponent implements AfterViewInit, OnChanges, OnDestroy {
  @ViewChild('safeIframe') iframe?: ElementRef<HTMLIFrameElement>;
  
  @Input() content: string = '';
  @Input() cssClass: string = '';
  @Input() cssStyle: string = '';
  @Input() loadingContent: string = '<html><body style="display: flex; align-items: center; justify-content: center; height: 100vh; font-family: system-ui;">Loading...</body></html>';

  /**
   * Opaque tag for the current content -- echoed back by (rendered) so the host
   * can tell which content actually made it onto the screen.
   */
  @Input() contentKey: string = '';

  /** Fires once real content has been written AND painted by the frame. */
  @Output() rendered = new EventEmitter<string>();

  private visibilityChangeListener?: () => void;
  private intersectionObserver?: IntersectionObserver;
  private hasWrittenContent = false;
  private writtenKey = '';

  constructor(
    private ngZone: NgZone,
    private toastService: ToastNotificationService,
    private shortcuts: KeyboardShortcutService
  ) {}

  ngAfterViewInit() {
    // Set initial content after view is initialized
    setTimeout(() => {
      this.updateContent();
    }, 0);

    // Set up visibility monitoring to handle tab switches
    this.setupVisibilityMonitoring();
  }

  ngOnDestroy() {
    this.cleanupVisibilityMonitoring();
  }

  ngOnChanges(changes: SimpleChanges) {
    // Write as soon as the content arrives -- deferring by a frame here was
    // visible as a flash of the loading placeholder on every message click
    if (changes['content'] && !changes['content'].firstChange) {
      this.updateContent();
      return;
    }

    // A new key over byte-identical content (the same email sent twice) leaves
    // nothing to rewrite -- but the host is still waiting to hear that this key
    // reached the screen, so say so rather than leaving it loading forever.
    if (changes['contentKey'] && !changes['contentKey'].firstChange && this.content && this.hasWrittenContent) {
      this.rendered.emit(this.contentKey);
    }
  }

  private updateContent() {
    if (!this.iframe?.nativeElement?.isConnected) return;

    // While the next message's content is in flight the host passes empty
    // content. Rewriting the frame with a placeholder then would throw away
    // what is already rendered for no benefit -- the caller covers the frame
    // while it loads -- so only the first write falls back to the placeholder.
    if (!this.content && this.hasWrittenContent) return;

    this.setIframeContent(this.iframe.nativeElement, this.content || this.loadingContent);
  }

  private setIframeContent(iframe: HTMLIFrameElement, content: string) {
    if (this.writeDocument(iframe, content)) {
      return;
    }

    // The frame is unwritable -- it navigated somewhere cross-origin, so its
    // document can no longer be reached. Reset it to a blank same-origin
    // document and write once that load completes, otherwise the message view
    // stays stuck on whatever it navigated to.
    const onLoad = () => {
      iframe.removeEventListener('load', onLoad);

      if (!this.writeDocument(iframe, content)) {
        iframe.srcdoc = content;
        this.notifyWhenPainted(iframe, content);
      }
    };

    iframe.addEventListener('load', onLoad);
    iframe.src = 'about:blank';
  }

  /** Writes the document directly; returns false when the frame is unreachable. */
  private writeDocument(iframe: HTMLIFrameElement, content: string): boolean {
    try {
      const doc = iframe.contentDocument || iframe.contentWindow?.document;
      if (!doc) return false;

      doc.open();
      doc.write(content);
      doc.close();

      // doc.open() keeps the frame's scroll offset. A new message starts at the
      // top; a rewrite of the same one (theme change) stays where it was.
      if (this.contentKey !== this.writtenKey) {
        iframe.contentWindow?.scrollTo(0, 0);
        this.writtenKey = this.contentKey;
      }

      this.attachLinkHandler(doc);
      this.attachKeyRelay(doc);
      this.hasWrittenContent = true;
      this.notifyWhenPainted(iframe, content);
      return true;
    } catch {
      return false;
    }
  }

  /**
   * Tells the host the frame is actually showing this content. The write itself
   * is synchronous but the frame still has to lay the document out, so we wait
   * for a frame inside the child document -- lifting a loading veil on the
   * write alone uncovers the previous message for a beat.
   *
   * The placeholder never counts as rendered: only real content resolves the
   * key the host is waiting on.
   */
  private notifyWhenPainted(iframe: HTMLIFrameElement, content: string): void {
    if (content !== this.content || !this.content) return;

    const key = this.contentKey;
    const done = () => this.ngZone.run(() => this.rendered.emit(key));
    const raf = iframe.contentWindow?.requestAnimationFrame?.bind(iframe.contentWindow);

    if (!raf) {
      done();
      return;
    }

    // two frames: the first lands after layout, the second after it has painted
    raf(() => raf(done));
  }

  /**
   * The message document is written same-origin, so clicks inside it can be
   * handled here rather than by the sandboxed frame. Every link opens in a
   * new tab; file:// links get special treatment because browsers refuse to
   * navigate to them from an http(s) page.
   */
  private attachLinkHandler(doc: Document): void {
    doc.addEventListener('click', (event: MouseEvent) => {
      const target = event.target as HTMLElement | null;
      const anchor = target?.closest?.('a') as HTMLAnchorElement | null;
      if (!anchor) return;

      const href = anchor.getAttribute('href');
      if (!href || href.startsWith('#')) return;

      // The frame can't navigate anywhere useful; handle it from the host
      event.preventDefault();

      this.ngZone.run(() => this.openLink(href));
    });
  }

  /**
   * Clicking into an email moves keyboard focus into this frame, and its key
   * presses never reach the app's document -- so j/k would stop working until
   * you clicked back on the list. Hand them to the shortcut service.
   *
   * Re-attached on every write: doc.open() drops the document's listeners.
   */
  private attachKeyRelay(doc: Document): void {
    doc.addEventListener('keydown', (event: KeyboardEvent) => this.shortcuts.handle(event));
  }

  private openLink(href: string): void {
    // a new tab would execute a javascript:/data: URL in a window that
    // inherits this origin -- never hand it an email-controlled scheme.
    // Browsers drop tab/LF/CR anywhere in a URL and trim leading controls,
    // so "java\tscript:" is still javascript: -- check what they will run.
    const normalized = href.replace(/[\t\n\r]/g, '').replace(/^[\u0000-\u0020]+/, '');
    if (/^(javascript|data|vbscript):/i.test(normalized)) {
      this.toastService.showWarning('Blocked a link with an unsafe scheme');
      return;
    }

    if (/^file:/i.test(href)) {
      // Browsers block file:// navigation from an http(s) page and always
      // will -- hand the path over instead so it can be pasted somewhere useful
      navigator.clipboard?.writeText(href).then(
        () => this.toastService.showInfo('Browsers block file:// links — path copied to the clipboard'),
        () => this.toastService.showWarning(`Browsers block file:// links: ${href}`)
      );
      return;
    }

    openInNewTab(href);
  }

  private setupVisibilityMonitoring() {
    if (!this.iframe) return;

    // Monitor when the iframe becomes visible using Intersection Observer
    this.intersectionObserver = new IntersectionObserver((entries) => {
      this.ngZone.run(() => {
        entries.forEach(entry => {
          if (entry.isIntersecting && entry.intersectionRatio > 0) {
            // Becoming visible only needs a rewrite if the frame actually lost
            // its content (tab switch); rewriting unconditionally on a timer
            // delayed every first paint by that timer's length
            this.checkAndRefreshContent();
          }
        });
      });
    }, {
      threshold: 0.1, // Trigger when at least 10% is visible
      rootMargin: '10px'
    });

    this.intersectionObserver.observe(this.iframe.nativeElement);

    // Also listen for document visibility changes (tab switches)
    this.visibilityChangeListener = () => {
      if (!document.hidden && this.iframe) {
        // document became visible -- check content
        this.checkAndRefreshContent();
      }
    };

    document.addEventListener('visibilitychange', this.visibilityChangeListener);
  }

  private cleanupVisibilityMonitoring() {
    if (this.intersectionObserver) {
      this.intersectionObserver.disconnect();
      this.intersectionObserver = undefined;
    }

    if (this.visibilityChangeListener) {
      document.removeEventListener('visibilitychange', this.visibilityChangeListener);
      this.visibilityChangeListener = undefined;
    }
  }

  private checkAndRefreshContent() {
    if (!this.iframe) return;

    try {
      const doc = this.iframe.nativeElement.contentDocument;
      const isEmpty = !doc || !doc.body || doc.body.innerHTML.trim() === '';
      
      if (isEmpty) {
        // content empty -- refresh
        this.updateContent();
      }
    } catch (error) {
      // content unreachable -- refresh anyway
      this.updateContent();
    }
  }

  /**
   * Force refresh the iframe content - useful for theme changes
   */
  public refreshContent() {
    this.updateContent();
  }
}
