package com.example.chemvr.entity;

import java.util.List;

public class QAResponse {
    private String answer;
    private boolean accurate;
    private String recommendLink;
    private List<String> relatedTopics;
    private String chemicalFormula;
    private String engine = "knowledge-base";
    private boolean usedRetrieval;

    public QAResponse() {}

    public QAResponse(String answer, boolean accurate, String recommendLink) {
        this.answer = answer;
        this.accurate = accurate;
        this.recommendLink = recommendLink;
    }

    public QAResponse(String answer, boolean accurate, String recommendLink, List<String> relatedTopics, String chemicalFormula) {
        this.answer = answer;
        this.accurate = accurate;
        this.recommendLink = recommendLink;
        this.relatedTopics = relatedTopics;
        this.chemicalFormula = chemicalFormula;
    }

    public String getAnswer() { return answer; }
    public void setAnswer(String answer) { this.answer = answer; }
    public boolean isAccurate() { return accurate; }
    public void setAccurate(boolean accurate) { this.accurate = accurate; }
    public String getRecommendLink() { return recommendLink; }
    public void setRecommendLink(String recommendLink) { this.recommendLink = recommendLink; }
    public List<String> getRelatedTopics() { return relatedTopics; }
    public void setRelatedTopics(List<String> relatedTopics) { this.relatedTopics = relatedTopics; }
    public String getChemicalFormula() { return chemicalFormula; }
    public void setChemicalFormula(String chemicalFormula) { this.chemicalFormula = chemicalFormula; }
    public String getEngine() { return engine; }
    public void setEngine(String engine) { this.engine = engine; }
    public boolean isUsedRetrieval() { return usedRetrieval; }
    public void setUsedRetrieval(boolean usedRetrieval) { this.usedRetrieval = usedRetrieval; }
}
