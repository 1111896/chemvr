/**
 * ChemVR 教师端前端鉴权（生产模式 demo-mode=false 时启用）。
 *
 * 职责：
 * 1. 全局覆写 window.fetch：所有 /api/ 请求自动携带 Authorization: Bearer <token>；
 *    收到 401（教师端接口且非登录接口）时清除 token 并跳转登录页。
 * 2. ChemVRAuth.require()：页面加载时探测后端鉴权状态——
 *    - 401            -> 跳转 login.html（生产模式未登录）
 *    - 200 demoMode   -> 直接放行（演示模式无需登录）
 *    - 200 未认证      -> 跳转 login.html
 * 3. ChemVRAuth.token()：供 EventSource 等无法携带 header 的场景追加 ?token=。
 */
(function (global) {
    'use strict';

    var TOKEN_KEY = 'chemvr_token';
    var LOGIN_URL = 'login.html';

    function getToken() {
        try { return localStorage.getItem(TOKEN_KEY) || ''; } catch (e) { return ''; }
    }

    function setToken(t) {
        try {
            if (t) { localStorage.setItem(TOKEN_KEY, t); } else { localStorage.removeItem(TOKEN_KEY); }
        } catch (e) { /* ignore */ }
    }

    function redirectToLogin() {
        var next = encodeURIComponent(location.pathname + location.search);
        location.replace(LOGIN_URL + '?next=' + next);
    }

    // ---- 1. 全局 fetch 覆写 ----
    var originalFetch = global.fetch.bind(global);
    global.fetch = function (input, init) {
        var url = typeof input === 'string' ? input : (input && input.url) || '';
        var opts = init || {};
        var headers = new Headers(opts.headers || {});
        var token = getToken();

        if (url.indexOf('/api/') === 0 && token && !headers.has('Authorization')) {
            headers.set('Authorization', 'Bearer ' + token);
        }
        var nextOpts = Object.assign({}, opts, { headers: headers });

        return originalFetch(input, nextOpts).then(function (resp) {
            var isTeacherApi = url.indexOf('/api/teacher/') === 0;
            var isLogin = url.indexOf('/api/teacher/login') >= 0;
            if (resp.status === 401 && isTeacherApi && !isLogin) {
                setToken('');
                redirectToLogin();
                throw new Error('unauthorized');
            }
            return resp;
        });
    };

    // ---- 2. 鉴权状态探测 ----
    function requireAuth() {
        return originalFetch('/api/teacher/auth/status', { cache: 'no-store' })
            .then(function (resp) {
                if (resp.status === 401) { redirectToLogin(); return false; }
                if (!resp.ok) { return true; } // 服务异常时放行，避免把用户困在登录页
                return resp.json().then(function (data) {
                    if (data && data.demoMode) { return true; }      // 演示模式：放行
                    if (data && data.authenticated) { return true; } // 已带有效 token：放行
                    redirectToLogin();
                    return false;
                });
            })
            .catch(function () {
                // 网络不可达：放行并交给看板自身的离线兜底
                return true;
            });
    }

    // ---- 3. 登出 ----
    function logout() {
        setToken('');
        redirectToLogin();
    }

    global.ChemVRAuth = {
        getToken: getToken,
        token: getToken,
        setToken: setToken,
        require: requireAuth,
        logout: logout,
        redirectToLogin: redirectToLogin,
        TOKEN_KEY: TOKEN_KEY
    };
})(window);
