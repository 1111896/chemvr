-- ChemVR V2：高频查询字段索引（性能优化）
-- 教师看板按学生/实验/时间范围查询，VR 端按 run_id 聚合，均需索引加速。

-- 实验会话：按学生/实验/状态筛选
CREATE INDEX idx_experiment_session_student ON experiment_session(student_id);
CREATE INDEX idx_experiment_session_experiment ON experiment_session(experiment_id);
CREATE INDEX idx_experiment_session_status ON experiment_session(status);

-- 操作日志 & 危险操作：按会话查询
CREATE INDEX idx_operation_log_session ON operation_log(experiment_session_id);
CREATE INDEX idx_dangerous_operation_session ON dangerous_operation(experiment_session_id);

-- 实验日志（VR 上报主表，数据量最大）：复合索引覆盖常见查询
CREATE INDEX idx_experiment_logs_student ON experiment_logs(student_id);
CREATE INDEX idx_experiment_logs_experiment ON experiment_logs(experiment_id);
CREATE INDEX idx_experiment_logs_run ON experiment_logs(run_id);
CREATE INDEX idx_experiment_logs_timestamp ON experiment_logs(timestamp);
CREATE INDEX idx_experiment_logs_danger ON experiment_logs(is_danger, danger_level);

-- 成绩记录
CREATE INDEX idx_score_records_student ON score_records(student_id);
CREATE INDEX idx_score_records_experiment ON score_records(experiment_id);
CREATE INDEX idx_score_records_run ON score_records(run_id);
CREATE INDEX idx_score_records_submitted ON score_records(submitted_at);

-- 实验进度
CREATE INDEX idx_experiment_progress_student ON experiment_progress(student_id);
CREATE INDEX idx_experiment_progress_experiment ON experiment_progress(experiment_id);
CREATE INDEX idx_experiment_progress_run ON experiment_progress(run_id);

-- 问答日志
CREATE INDEX idx_qa_logs_student ON qa_logs(student_id);
CREATE INDEX idx_qa_logs_experiment ON qa_logs(experiment_id);

-- 学生学号唯一索引（防重复注册）
CREATE UNIQUE INDEX idx_student_number ON student(student_number);
