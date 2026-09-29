package com.example.chemvr.util;

/**
 * 敏感字段脱敏工具。
 */
public final class MaskUtil {

    private MaskUtil() {
    }

    /**
     * 学号等标识脱敏：保留前 2 后 2，中间掩码。
     * 例：2024001 → 20***01；长度不足 5 时整体掩码。
     */
    public static String maskId(String id) {
        if (id == null || id.isBlank()) {
            return id;
        }
        String trimmed = id.trim();
        if (trimmed.length() <= 4) {
            return "****";
        }
        return trimmed.substring(0, 2) + "****" + trimmed.substring(trimmed.length() - 2);
    }
}
