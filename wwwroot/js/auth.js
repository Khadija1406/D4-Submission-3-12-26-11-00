(function () {
    const landing = document.querySelector('main');
    const login = document.getElementById('pulse-login');
    const signup = document.getElementById('pulse-signup');

    function route() {
        const hash = location.hash.toLowerCase();
        const isLogin = hash === '#login';
        const isSignup = hash === '#signup';
        if (login) login.classList.toggle('is-active', isLogin);
        if (signup) signup.classList.toggle('is-active', isSignup);
        if (landing && !document.body.classList.contains('app-open')) {
            landing.style.display = (isLogin || isSignup) ? 'none' : '';
        }
        document.body.classList.toggle('auth-open', isLogin || isSignup);
        if (isLogin || isSignup) { window.scrollTo(0, 0); }
    }

    window.addEventListener('hashchange', route);
    route();

    // Password visibility toggle
    document.querySelectorAll('[data-toggle-password]').forEach(btn => {
        btn.addEventListener('click', () => {
            const field = document.getElementById(btn.dataset.togglePassword);
            if (!field) return;
            const isPassword = field.type === 'password';
            field.type = isPassword ? 'text' : 'password';
            btn.setAttribute('aria-label', isPassword ? 'Hide password' : 'Show password');
            btn.classList.toggle('is-showing', isPassword);
        });
    });

    // Real-time password feedback (Min 8 characters)
    function attachPasswordLiveFeedback(inputSelector, feedbackSelector) {
        const input = document.querySelector(inputSelector);
        const feedback = document.querySelector(feedbackSelector);
        if (!input || !feedback) return;

        input.addEventListener('input', () => {
            const len = input.value.length;
            if (len === 0) {
                feedback.innerHTML = '<small class="text-muted"><i class="bi bi-shield-check me-1"></i> Minimum 8 characters required</small>';
                feedback.className = 'auth-pwd-feedback';
            } else if (len < 8) {
                const remaining = 8 - len;
                feedback.innerHTML = `<small class="text-danger"><i class="bi bi-exclamation-circle me-1"></i> ${len} / 8 characters (${remaining} more needed)</small>`;
                feedback.className = 'auth-pwd-feedback is-invalid';
            } else {
                feedback.innerHTML = `<small class="text-success"><i class="bi bi-check-circle-fill me-1"></i> ${len} characters (Password meets requirement)</small>`;
                feedback.className = 'auth-pwd-feedback is-valid';
            }
        });
    }

    attachPasswordLiveFeedback('#login-password', '#login-pwd-feedback');
    attachPasswordLiveFeedback('#signup-password', '#signup-pwd-feedback');

    // AJAX Auth Forms (ASP.NET Core Identity + Sessions)
    document.querySelectorAll('[data-auth-form]').forEach(form => {
        form.addEventListener('submit', async e => {
            e.preventDefault();
            const toast = form.querySelector('.auth-toast');
            if (!form.reportValidity()) return;

            const isSignup = form.dataset.authForm === 'signup';

            if (isSignup) {
                const name = form.querySelector('#signup-name').value.trim();
                const email = form.querySelector('#signup-email').value.trim();
                const password = form.querySelector('#signup-password').value;
                const confirm = form.querySelector('#signup-confirm').value;

                if (!name) {
                    toast.textContent = 'Please enter your name.';
                    toast.classList.add('show', 'is-error');
                    form.querySelector('#signup-name').focus();
                    return;
                }

                if (!password || password.length < 8) {
                    toast.textContent = 'Password must be at least 8 characters long.';
                    toast.classList.add('show', 'is-error');
                    form.querySelector('#signup-password').focus();
                    return;
                }

                if (password !== confirm) {
                    toast.textContent = 'Passwords do not match. Please verify and try again.';
                    toast.classList.add('show', 'is-error');
                    form.querySelector('#signup-confirm').focus();
                    return;
                }

                toast.textContent = 'Creating your account...';
                toast.classList.remove('is-error');
                toast.classList.add('show');

                try {
                    const res = await fetch('/Account/RegisterAjax', {
                        method: 'POST',
                        headers: { 'Content-Type': 'application/json' },
                        body: JSON.stringify({ name, email, password, confirmPassword: confirm })
                    });
                    const data = await res.json();

                    if (data.success) {
                        toast.textContent = data.message || 'Account created successfully!';
                        toast.classList.remove('is-error');
                        toast.classList.add('show');

                        const cleanName = (data.user && data.user.name) ? data.user.name : name;
                        window.__PULSE_AUTH__ = true;
                        window.__INITIAL_USER__ = cleanName;
                        window.__INITIAL_EMAIL__ = (data.user && data.user.email) ? data.user.email : email;

                        if (window.PulseApp && window.PulseApp.onAuthenticated) {
                            await window.PulseApp.onAuthenticated();
                        }
                        setTimeout(() => {
                            location.hash = '#dashboard';
                        }, 600);
                    } else {
                        toast.textContent = data.message || 'Account creation could not be completed.';
                        toast.classList.add('show', 'is-error');
                    }
                } catch (err) {
                    console.error('Signup error:', err);
                    toast.textContent = 'Network error while creating account. Please try again.';
                    toast.classList.add('show', 'is-error');
                }
            } else {
                const emailInput = form.querySelector('#login-email');
                const passwordInput = form.querySelector('#login-password');
                const email = emailInput.value.trim();
                const password = passwordInput.value;
                const remember = form.querySelector('input[name="remember"]')?.checked || false;

                if (!email) {
                    toast.textContent = 'Please enter your username or email address.';
                    toast.classList.add('show', 'is-error');
                    emailInput.focus();
                    return;
                }

                if (!password || password.length < 8) {
                    toast.textContent = 'Password must be at least 8 characters long.';
                    toast.classList.add('show', 'is-error');
                    passwordInput.focus();
                    return;
                }

                toast.textContent = 'Verifying credentials...';
                toast.classList.remove('is-error');
                toast.classList.add('show');

                try {
                    const res = await fetch('/Account/LoginAjax', {
                        method: 'POST',
                        headers: { 'Content-Type': 'application/json' },
                        body: JSON.stringify({ email, password, rememberMe: remember })
                    });
                    const data = await res.json();

                    if (data.success) {
                        toast.textContent = data.message || 'Sign in successful!';
                        toast.classList.remove('is-error');
                        toast.classList.add('show');

                        const cleanName = (data.user && data.user.name) ? data.user.name : '';
                        window.__PULSE_AUTH__ = true;
                        window.__INITIAL_USER__ = cleanName;
                        window.__INITIAL_EMAIL__ = (data.user && data.user.email) ? data.user.email : '';

                        if (window.PulseApp && window.PulseApp.onAuthenticated) {
                            await window.PulseApp.onAuthenticated();
                        }
                        setTimeout(() => {
                            location.hash = '#dashboard';
                        }, 600);
                    } else {
                        toast.textContent = data.message || 'Sign in failed. Only registered accounts may enter.';
                        toast.classList.add('show', 'is-error');
                    }
                } catch (err) {
                    console.error('Login error:', err);
                    toast.textContent = 'Network error while logging in. Please check your connection.';
                    toast.classList.add('show', 'is-error');
                }
            }
        });
    });

    // Reset password helper
    document.querySelectorAll('[data-demo-link="reset"]').forEach(a => {
        a.addEventListener('click', e => {
            e.preventDefault();
            const t = a.closest('form').querySelector('.auth-toast');
            t.textContent = 'Please contact support or verify your registered credentials to reset your password.';
            t.classList.remove('is-error');
            t.classList.add('show');
        });
    });
})();
