using Microsoft.Web.WebView2.Core;

namespace Tily.Host.Bridge;

internal static class BrowserPointer
{
    public const string PointedMessage = "tily.pointed";

    private const string StopScript = "window.__tilyPointer?.stop()";

    private const string StartScript = """
        (() => {
          window.__tilyPointer?.stop()
          const accent = 'rgba(122, 159, 139, '
          const box = document.createElement('div')
          box.style.cssText = 'position:fixed;z-index:2147483647;pointer-events:none;display:none;border:2px solid ' + accent + '0.95);background:' + accent + '0.25);border-radius:2px'
          const label = document.createElement('div')
          label.style.cssText = 'position:fixed;z-index:2147483647;pointer-events:none;display:none;padding:2px 6px;border-radius:3px;background:#1e2123;color:#d8dbd7;font:12px Segoe UI,sans-serif'
          document.documentElement.append(box, label)
          const pathOf = (node) => {
            const parts = []
            while (node && node.nodeType === 1 && parts.length < 5) {
              if (node.id) {
                parts.unshift(node.localName + '#' + CSS.escape(node.id))
                break
              }
              let part = node.localName + [...node.classList].slice(0, 2).map((name) => '.' + CSS.escape(name)).join('')
              const parent = node.parentElement
              const twins = parent ? [...parent.children].filter((child) => child.localName === node.localName) : []
              if (twins.length > 1) {
                part += ':nth-of-type(' + (twins.indexOf(node) + 1) + ')'
              }
              parts.unshift(part)
              node = parent
            }
            return parts.join(' > ')
          }
          const describe = (element) => {
            const fiberKey = Object.keys(element).find((key) => key.startsWith('__reactFiber$'))
            let component = null
            for (let fiber = fiberKey ? element[fiberKey] : null; fiber && !component; fiber = fiber.return) {
              if (typeof fiber.type === 'function' && fiber.type.name) {
                component = fiber.type.name
              }
            }
            const bounds = element.getBoundingClientRect()
            return {
              selector: pathOf(element),
              tag: element.localName,
              text: (element.innerText || element.value || '').trim().slice(0, 300),
              component,
              width: Math.round(bounds.width),
              height: Math.round(bounds.height),
              html: element.outerHTML.slice(0, 600)
            }
          }
          const show = (event) => {
            const element = document.elementFromPoint(event.clientX, event.clientY)
            if (!element) {
              return
            }
            const bounds = element.getBoundingClientRect()
            Object.assign(box.style, { display: 'block', left: bounds.left + 'px', top: bounds.top + 'px', width: bounds.width + 'px', height: bounds.height + 'px' })
            label.textContent = element.localName + (element.id ? '#' + element.id : '') + ' · ' + Math.round(bounds.width) + '×' + Math.round(bounds.height)
            Object.assign(label.style, { display: 'block', left: bounds.left + 'px', top: Math.max(0, bounds.top - 22) + 'px' })
          }
          const swallow = (event) => {
            event.preventDefault()
            event.stopPropagation()
          }
          const pick = (event) => {
            swallow(event)
            const element = document.elementFromPoint(event.clientX, event.clientY)
            stop()
            window.chrome.webview.postMessage({ type: 'tily.pointed', element: element ? describe(element) : null })
          }
          const cancel = (event) => {
            if (event.key === 'Escape') {
              swallow(event)
              stop()
              window.chrome.webview.postMessage({ type: 'tily.pointed', element: null })
            }
          }
          const listeners = [['mousemove', show], ['mousedown', swallow], ['mouseup', swallow], ['click', pick], ['keydown', cancel]]
          const stop = () => {
            listeners.forEach(([name, listener]) => document.removeEventListener(name, listener, true))
            box.remove()
            label.remove()
            delete window.__tilyPointer
          }
          listeners.forEach(([name, listener]) => document.addEventListener(name, listener, true))
          window.__tilyPointer = { stop }
        })()
        """;

    public static async Task StartAsync(CoreWebView2 core) => await core.ExecuteScriptAsync(StartScript);

    public static async Task StopAsync(CoreWebView2 core) => await core.ExecuteScriptAsync(StopScript);
}
