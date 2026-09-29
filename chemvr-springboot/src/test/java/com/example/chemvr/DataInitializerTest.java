package com.example.chemvr;

import com.example.chemvr.model.Experiment;
import com.example.chemvr.model.Student;
import com.example.chemvr.service.ChemVRService;
import org.junit.jupiter.api.Test;

import java.util.Arrays;
import java.util.Collections;

import static org.mockito.ArgumentMatchers.anyInt;
import static org.mockito.ArgumentMatchers.anyString;
import static org.mockito.ArgumentMatchers.eq;
import static org.mockito.Mockito.mock;
import static org.mockito.Mockito.never;
import static org.mockito.Mockito.times;
import static org.mockito.Mockito.verify;
import static org.mockito.Mockito.when;

class DataInitializerTest {

    private final DataInitializer initializer = new DataInitializer();

    @Test
    void shouldCreateAllPresetDataWhenDatabaseIsEmpty() throws Exception {
        ChemVRService service = mock(ChemVRService.class);
        when(service.getAllExperiments()).thenReturn(Collections.emptyList());
        when(service.getAllStudents()).thenReturn(Collections.emptyList());

        initializer.initData(service).run(null);

        verify(service, times(8)).createExperiment(anyString(), anyString(), anyString(), anyInt(), anyInt(), anyInt());
        verify(service, times(3)).createStudent(anyString(), anyString(), anyString());
    }

    @Test
    void shouldOnlyCreateMissingDataWhenSomeDataAlreadyExists() throws Exception {
        ChemVRService service = mock(ChemVRService.class);

        Experiment existingExperiment = new Experiment();
        existingExperiment.setName("浓硫酸稀释实验");
        Student existingStudent = new Student();
        existingStudent.setStudentNumber("2024001");

        when(service.getAllExperiments()).thenReturn(Arrays.asList(existingExperiment));
        when(service.getAllStudents()).thenReturn(Arrays.asList(existingStudent));

        initializer.initData(service).run(null);

        verify(service, times(7)).createExperiment(anyString(), anyString(), anyString(), anyInt(), anyInt(), anyInt());
        verify(service, never()).createExperiment(eq("浓硫酸稀释实验"), anyString(), anyString(), anyInt(), anyInt(), anyInt());
        verify(service, times(2)).createStudent(anyString(), anyString(), anyString());
        verify(service, never()).createStudent(anyString(), anyString(), eq("2024001"));
    }
}
