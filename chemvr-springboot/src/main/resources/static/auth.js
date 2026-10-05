/**
 * ChemVR 教师端前端鉴权（生产模式 demo-mode=false 时启用）。
 *
 * 职责：
 * 1. 全局覆写 window.fetch：所有 /api/v1/ 请求自动携带 Authorization: Bearer <token>；
 *    响应自动解包统一响应体 Result<T>（返回 data 字段，code!=200 时抛错）；
 *    收到 401（教师端接口且非登录/refresh 接口）时自动用 refreshToken 续期，
 *    续期成功后重试原请求；续期失败则清除 token 并跳转登录页。
 * 2. ChemVRAuth.require()：页面加载时探测后端鉴权状态。
 * 3. ChemVRAuth.token()：供 EventSource 等无法携带 header 的场景追加 ?token=。
 * 4. 并发刷新保护：多个请求同时 401 时只触发一次 refresh，其余请求排队等待。
 */
(function (global) {
    'use strict';

    var TOKEN_KEY = 'chemvr_token';
    var REFRESH_KEY = 'chemvr_refresh_token';
    var LOGIN_URL = 'login.html';
    var API_PREFIX = '/api/v1/';
    var REFRESH_URL = API_PREFIX + 'teacher/auth/refresh';

    // ---- token 存储 ----
    function getToken() {
        try { return localStorage.getItem(TOKEN_KEY) || ''; } catch (e) { return ''; }
    }
    function setToken(t) {
        try { if (t) localStorage.setItem(TOKEN_KEY, t); else localStorage.removeItem(TOKEN_KEY); } catch (e) {}
    }
    function getRefreshToken() {
        try { return localStorage.getItem(REFRESH_KEY) || ''; } catch (e) { return ''; }
    }
    function setRefreshToken(t) {
        try { if (t) localStorage.setItem(REFRESH_KEY, t); else localStorage.removeItem(REFRESH_KEY); } catch (e) {}
    }
    function clearAllTokens() {
        setToken('');
        setRefreshToken('');
    }

    function redirectToLogin() {
        var next = encodeURIComponent(location.pathname + location.search);
        location.replace(LOGIN_URL + '?next=' + next);
    }

    function isApiUrl(url) {
        return typeof url === 'string' && url.indexOf(API_PREFIX) === 0;
    }

    // ---- refresh token 续期（带并发保护） ----
    var refreshPromise = null;
    function doRefresh() {
        if (refreshPromise) return refreshPromise;
        var rt = getRefreshToken();
        if (!rt) {
            return Promise.reject(new Error('no refresh token'));
        }
        refreshPromise = fetch(REFRESH_URL, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ refreshToken: rt })
        }).then(function (resp) {
            if (resp.status !== 200) throw new Error('refresh failed: ' + resp.status);
            return resp.json();
        }).then(function (body) {
            // body 可能是统一响应体 {code,message,data} 或原始 {token,accessToken}
            var data = (body && body.data) ? body.data : body;
            var newToken = data.accessToken || data.token;
            if (!newToken) throw new Error('refresh response missing token');
            setToken(newToken);
            return newToken;
        }).catch(function (err) {
            clearAllTokens();
            throw err;
        }).finally(function () {
            refreshPromise = null;
        });
        return refreshPromise;
    }

    // ---- 1. 全局 fetch 覆写 ----
    var originalFetch = global.fetch.bind(global);
    global.fetch = function (input, init) {
        var url = typeof input === 'string' ? input : (input && input.url) || '';
        var opts = init || {};
        var headers = new Headers(opts.headers || {});
        var token = getToken();
        var api = isApiUrl(url);
        var isRefresh = url.indexOf(REFRESH_URL) >= 0;
        var isLogin = url.indexOf(API_PREFIX + 'teacher/login') >= 0;

        if (api && token && !headers.has('Authorization')) {
            headers.set('Authorization', 'Bearer ' + token);
        }
        var nextOpts = Object.assign({}, opts, { headers: headers });

        return originalFetch(input, nextOpts).then(function (resp) {
            // 401 自动续期：教师端接口（非登录/refresh）且有 refreshToken
            var isTeacherApi = url.indexOf(API_PREFIX + 'teacher/') === 0;
            if (resp.status === 401 && isTeacherApi && !isLogin && !isRefresh && getRefreshToken()) {
                return doRefresh().then(function (newToken) {
                    // 续期成功，用新 token 重试原请求
                    var retryHeaders = new Headers(opts.headers || {});
                    retryHeaders.set('Authorization', 'Bearer ' + newToken);
                    var retryOpts = Object.assign({}, opts, { headers: retryHeaders });
                    return originalFetch(input, retryOpts);
                }).catch(function () {
                    // 续期失败，跳转登录
                    clearAllTokens();
                    redirectToLogin();
                    throw new Error('unauthorized');
                });
            }

            // 401 且无 refreshToken：直接跳转
            if (resp.status === 401 && isTeacherApi && !isLogin && !isRefresh) {
                clearAllTokens();
                redirectToLogin();
                throw new Error('unauthorized');
            }

            // 统一响应体自动解包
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
                        return body;
                    });
                };
            }
            return resp;
        });
    };

    // ---- 2. 鉴权状态探测 ----
    function requireAuth() {
        return global.fetch(API_PREFIX + 'teacher/auth/status', { cache: 'no-store' })
            .then(function (resp) {
                if (resp.status === 401) { redirectToLogin(); return false; }
                if (!resp.ok) { return true; }
                return resp.json().then(function (data) {
                    if (data && data.demoMode) { return true; }
                    if (data && data.authenticated) { return true; }
                    redirectToLogin();
                    return false;
                });
            })
            .catch(function () { return true; });
    }

    // ---- 3. 登出 ----
    function logout() {
        clearAllTokens();
        redirectToLogin();
    }

    global.ChemVRAuth = {
        getToken: getToken,
        token: getToken,
        setToken: setToken,
        getRefreshToken: getRefreshToken,
        setRefreshToken: setRefreshToken,
        require: requireAuth,
        logout: logout,
        redirectToLogin: redirectToLogin,
        API_PREFIX: API_PREFIX,
        TOKEN_KEY: TOKEN_KEY,
        REFRESH_KEY: REFRESH_KEY
    };
})(window);
