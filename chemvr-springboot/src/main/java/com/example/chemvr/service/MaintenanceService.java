package com.example.chemvr.service;

import com.example.chemvr.repository.AuditLogRepository;
import com.example.chemvr.repository.ExperimentProgressRepository;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.time.LocalDateTime;

/**
 * 定时维护服务：自动清理过期数据，防止数据库无限增长。
 *
 * <ul>
 *   <li>每天凌晨 3 点清理超过 24h 的实验进度会话（progress_tracking）</li>
 *   <li>每天凌晨 3:30 清理超过 30 天的审计日志</li>
 * </ul>
 * 可通过 {@code chemvr.maintenance.enabled=false} 关闭。
 */
@Service
public class MaintenanceService {

    private static final Logger log = LoggerFactory.getLogger(MaintenanceService.class);

    private final ExperimentProgressRepository progressRepository;
    private final AuditLogRepository auditLogRepository;
    private final boolean enabled;

    public MaintenanceService(
            ExperimentProgressRepository progressRepository,
            AuditLogRepository auditLogRepository,
            @Value("${chemvr.maintenance.enabled:true}") boolean enabled) {
        this.progressRepository = progressRepository;
        this.auditLogRepository = auditLogRepository;
        this.enabled = enabled;
    }

    /** 每天 03:00 清理超过 24 小时的实验进度会话。 */
    @Scheduled(cron = "0 0 3 * * ?")
    @Transactional
    public void cleanExpiredProgress() {
        if (!enabled) return;
        LocalDateTime cutoff = LocalDateTime.now().minusHours(24);
        try {
            int deleted = progressRepository.deleteByUpdatedAtBefore(cutoff);
            if (deleted > 0) log.info("定时清理：删除 {} 条过期实验进度（>24h）", deleted);
        } catch (Exception e) {
            log.warn("定时清理进度失败: {}", e.getMessage());
        }
    }

    /** 每天 03:30 清理超过 30 天的审计日志。 */
    @Scheduled(cron = "0 30 3 * * ?")
    @Transactional
    public void cleanOldAuditLogs() {
        if (!enabled) return;
        LocalDateTime cutoff = LocalDateTime.now().minusDays(30);
        try {
            int deleted = auditLogRepository.deleteOlderThan(cutoff);
            if (deleted > 0) log.info("定时清理：删除 {} 条旧审计日志（>30天）", deleted);
        } catch (Exception e) {
            log.warn("定时清理审计日志失败: {}", e.getMessage());
        }
    }
}
