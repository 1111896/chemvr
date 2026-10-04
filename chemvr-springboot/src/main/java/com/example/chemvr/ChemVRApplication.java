package com.example.chemvr;

import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.boot.SpringApplication;
import org.springframework.boot.autoconfigure.SpringBootApplication;
import org.springframework.boot.autoconfigure.domain.EntityScan;
import org.springframework.cache.annotation.EnableCaching;
import org.springframework.context.annotation.ComponentScan;
import org.springframework.data.jpa.repository.config.EnableJpaRepositories;

@SpringBootApplication
@ComponentScan(basePackages = "com.example.chemvr")
@EntityScan(basePackages = "com.example.chemvr.model")
@EnableJpaRepositories(basePackages = "com.example.chemvr.repository")
@EnableCaching
public class ChemVRApplication {
    private static final Logger logger = LoggerFactory.getLogger(ChemVRApplication.class);

    public static void main(String[] args) {
        SpringApplication.run(ChemVRApplication.class, args);
        logger.info("ChemVR Backend started");
    }
}