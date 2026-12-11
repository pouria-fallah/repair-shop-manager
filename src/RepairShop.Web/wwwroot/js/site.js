for (const button of document.querySelectorAll("[data-print]")) {
    button.addEventListener("click", () => window.print());
}

for (const wrapper of document.querySelectorAll("[data-table-label]")) {
    const hint = document.createElement("p");
    hint.className = "table-scroll-hint";
    hint.textContent = "برای دیدن ستون‌های دیگر، جدول را افقی پیمایش کنید.";
    hint.hidden = true;
    wrapper.before(hint);

    const updateScrollState = () => {
        const overflows = wrapper.scrollWidth > wrapper.clientWidth + 1;
        hint.hidden = !overflows;
        if (overflows) {
            wrapper.tabIndex = 0;
            wrapper.setAttribute("role", "region");
            wrapper.setAttribute("aria-label", wrapper.dataset.tableLabel);
        } else {
            wrapper.removeAttribute("tabindex");
            wrapper.removeAttribute("role");
            wrapper.removeAttribute("aria-label");
        }
    };

    const observer = new ResizeObserver(updateScrollState);
    observer.observe(wrapper);
    observer.observe(wrapper.firstElementChild);
    updateScrollState();
}
