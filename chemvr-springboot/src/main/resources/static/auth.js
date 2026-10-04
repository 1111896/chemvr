/**
 * ChemVR 教师端前端鉴权（生产模式 demo-mode=false 时启用）。
 *
 * 职责：
 * 1. 全局覆写 window.fetch：所有 /api/v1/ 请求自动携带 Authorization: Bearer <token>；
 *    响应自动解包统一响应体 Result<T>（返回 data 字段，code!=200 时抛错）；
 *    收到 401（教师端接口且非登录接口）时清除 token 并跳转登录页。
 * 2. ChemVRAuth.require()：页面加载时探测后端鉴权状态。
 * 3. ChemVRAuth.token()：供 EventSource 等无法携带 header 的场景追加 ?token=。
 */
(function (global) {
    'use strict';

    var TOKEN_KEY = 'chemvr_token';
    var LOGIN_URL = 'login.html';
    var API_PREFIX = '/api/v1/';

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

    // 判断是否为业务 API（需要鉴权 + 统一响应体解包）
    function isApiUrl(url) {
        return typeof url === 'string' && url.indexOf(API_PREFIX) === 0;
    }

    // ---- 1. 全局 fetch 覆写 ----
    var originalFetch = global.fetch.bind(global);
    global.fetch = function (input, init) {
        var url = typeof input === 'string' ? input : (input && input.url) || '';
        var opts = init || {};
        var headers = new Headers(opts.headers || {});
        var token = getToken();
        var api = isApiUrl(url);

        if (api && token && !headers.has('Authorization')) {
            headers.set('Authorization', 'Bearer ' + token);
        }
        var nextOpts = Object.assign({}, opts, { headers: headers });

        return originalFetch(input, nextOpts).then(function (resp) {
            // 401 处理：教师端接口（非登录）清除 token 并跳转
            var isTeacherApi = url.indexOf(API_PREFIX + 'teacher/') === 0;
            var isLogin = url.indexOf(API_PREFIX + 'teacher/login') >= 0;
            if (resp.status === 401 && isTeacherApi && !isLogin) {
                setToken('');
                redirectToLogin();
                throw new Error('unauthorized');
            }

            // 统一响应体自动解包：重写 resp.json()，返回 Result.data；code!=200 抛错
            if (api) {
                var originalJson = resp.json.bind(resp);
                resp.json = function () {
                    return originalJson().then(function (body) {
                        if (body && typeof body === 'object' && 'code' in body && 'data' in body) {
                            if (body.code === 200) return body.data;
                            var err = new Error(body.message || ('API error ' + body.code));
                            err.code = body.code;
                            throw err;
                        }
                        return body; // 非标准响应（如 actuator）原样返回
                    });
                };
            }
            return resp;
        });
    };

    // ---- 2. 鉴权状态探测（走全局 fetch，自动解包 + 自动加 token） ----
    function requireAuth() {
        return global.fetch(API_PREFIX + 'teacher/auth/status', { cache: 'no-store' })
            .then(function (resp) {
                if (resp.status === 401) { redirectToLogin(); return false; }
                if (!resp.ok) { return true; }
                return resp.json().then(function (data) {
                    // data 已自动解包为原始 {demoMode, authenticated, ...}
                    if (data && data.demoMode) { return true; }
                    if (data && data.authenticated) { return true; }
                    redirectToLogin();
                    return false;
                });
            })
            .catch(function () {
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
        API_PREFIX: API_PREFIX,
        TOKEN_KEY: TOKEN_KEY
    };
})(window);
