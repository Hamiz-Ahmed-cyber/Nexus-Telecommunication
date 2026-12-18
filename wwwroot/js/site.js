/**
 * Nexus Modern Storefront - Interactive UI/UX Scripts
 */

document.addEventListener('DOMContentLoaded', () => {
    initStickyNavbar();
    initScrollAnimations();
    initNavbarSearch();
    initCartCounter();
    initClientFilterPills();
});

/**
 * 1. Glassmorphism Sticky Navbar scroll interaction
 */
function initStickyNavbar() {
    const navWrap = document.querySelector('.nx-navbar-wrap');
    if (!navWrap) return;

    const handleScroll = () => {
        if (window.scrollY > 20) {
            navWrap.classList.add('is-scrolled');
        } else {
            navWrap.classList.remove('is-scrolled');
        }
    };

    window.addEventListener('scroll', handleScroll, { passive: true });
    handleScroll();
}

/**
 * 2. IntersectionObserver for smooth fade-in animations on scroll
 */
function initScrollAnimations() {
    const animElements = document.querySelectorAll('.nx-fade-in');
    if (!animElements.length) return;

    if ('IntersectionObserver' in window) {
        const observer = new IntersectionObserver((entries, obs) => {
            entries.forEach(entry => {
                if (entry.isIntersecting) {
                    entry.target.classList.add('is-visible');
                    obs.unobserve(entry.target);
                }
            });
        }, {
            threshold: 0.12,
            rootMargin: '0px 0px -40px 0px'
        });

        animElements.forEach(el => observer.observe(el));
    } else {
        animElements.forEach(el => el.classList.add('is-visible'));
    }
}

/**
 * 3. Search Bar Interaction (Plan search & Quick Order Track)
 */
function initNavbarSearch() {
    const searchInput = document.querySelector('.nx-nav-search input');
    if (!searchInput) return;

    // Keyboard shortcut (press '/' anywhere to focus search)
    document.addEventListener('keydown', (e) => {
        if (e.key === '/' && document.activeElement !== searchInput && !['INPUT', 'TEXTAREA'].includes(document.activeElement.tagName)) {
            e.preventDefault();
            searchInput.focus();
            searchInput.select();
        }
    });

    // Form submit logic
    const form = searchInput.closest('form');
    if (form) {
        form.addEventListener('submit', (e) => {
            const val = searchInput.value.trim().toUpperCase();
            if (!val) {
                e.preventDefault();
                return;
            }

            // If 11 chars or matches Order ID format (e.g. B0000000001), redirect to Track
            if (val.length === 11 && /^[A-Z]\d{10}$/.test(val)) {
                e.preventDefault();
                window.location.href = `/Order/Track?id=${encodeURIComponent(val)}`;
            }
        });
    }
}

/**
 * 4. Cart / Order Queue Badge Micro-interaction
 */
function initCartCounter() {
    const badge = document.getElementById('navCartBadge');
    if (!badge) return;

    // Check if user has a pending selected plan in localStorage or session
    const savedPlan = localStorage.getItem('nx_selected_plan');
    if (savedPlan) {
        badge.textContent = '1';
        badge.style.display = 'flex';
    }

    // Function to trigger bounce animation when plan is selected
    window.bumpCartCounter = function(count) {
        badge.textContent = count;
        badge.style.display = 'flex';
        badge.classList.remove('bump');
        void badge.offsetWidth; // trigger reflow
        badge.classList.add('bump');
    };
}

/**
 * 5. Smooth Client-side Filter Pills for Instant Catalog Switching
 */
function initClientFilterPills() {
    const filterPills = document.querySelectorAll('[data-client-filter]');
    const planCards = document.querySelectorAll('[data-plan-type]');

    if (!filterPills.length || !planCards.length) return;

    filterPills.forEach(pill => {
        pill.addEventListener('click', (e) => {
            const filter = pill.getAttribute('data-client-filter');
            
            // If href is an anchor on the same page, prevent full navigation
            if (pill.getAttribute('href') && pill.getAttribute('href').startsWith('#')) {
                e.preventDefault();
            }

            filterPills.forEach(p => p.classList.remove('is-active'));
            pill.classList.add('is-active');

            planCards.forEach(card => {
                const type = card.getAttribute('data-plan-type');
                if (filter === 'all' || type === filter) {
                    card.parentElement.style.display = 'block';
                    card.parentElement.classList.add('nx-fade-in', 'is-visible');
                } else {
                    card.parentElement.style.display = 'none';
                }
            });
        });
    });
}
