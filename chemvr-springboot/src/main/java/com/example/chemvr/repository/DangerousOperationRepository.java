package com.example.chemvr.repository;

import com.example.chemvr.model.DangerousOperation;
import org.springframework.data.jpa.repository.JpaRepository;

public interface DangerousOperationRepository extends JpaRepository<DangerousOperation, Long> {
}
