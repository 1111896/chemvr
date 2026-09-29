package com.example.chemvr.service;

import jakarta.annotation.PostConstruct;
import nu.pattern.OpenCV;
import org.opencv.core.*;
import org.opencv.imgcodecs.Imgcodecs;
import org.opencv.imgproc.Imgproc;
import org.opencv.objdetect.CascadeClassifier;
import org.springframework.stereotype.Service;

import java.io.*;
import java.util.*;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.List;

@Service
public class OpenCVVisionService {

    private final AtomicBoolean initialized = new AtomicBoolean(false);
    private CascadeClassifier handCascade;
    private CascadeClassifier faceCascade;

    private static final Map<String, String> EQUIPMENT_COLORS = new LinkedHashMap<>();
    private static final Map<String, Double> DANGER_THRESHOLDS = new HashMap<>();

    static {
        EQUIPMENT_COLORS.put("beaker", "transparent_blue");
        EQUIPMENT_COLORS.put("flask", "transparent_green");
        EQUIPMENT_COLORS.put("test_tube", "transparent");
        EQUIPMENT_COLORS.put("reagent_bottle", "brown");
        EQUIPMENT_COLORS.put("spirit_lamp", "silver");
        EQUIPMENT_COLORS.put("graduated_cylinder", "transparent");

        DANGER_THRESHOLDS.put("tilt_angle_critical", 75.0);
        DANGER_THRESHOLDS.put("tilt_angle_warning", 45.0);
        DANGER_THRESHOLDS.put("proximity_danger", 0.15);
        DANGER_THRESHOLDS.put("proximity_warning", 0.30);
        DANGER_THRESHOLDS.put("temperature_critical", 80.0);
        DANGER_THRESHOLDS.put("temperature_warning", 50.0);
    }

    @PostConstruct
    public void init() {
        try {
            OpenCV.loadLocally();
            initialized.set(true);
            System.out.println("✔ OpenCV加载成功，版本: " + Core.VERSION);

            loadCascades();
        } catch (Exception e) {
            System.err.println("OpenCV加载失败: " + e.getMessage());
            System.err.println("视觉识别将使用降级模式");
        }
    }

    private void loadCascades() {
        try {
            String haarcascadePath = findCascadeFile("haarcascade_frontalface_default.xml");
            if (haarcascadePath != null) {
                faceCascade = new CascadeClassifier(haarcascadePath);
                System.out.println("✔ 人脸检测级联分类器加载成功");
            }
        } catch (Exception e) {
            System.out.println("人脸检测分类器未加载（非必需）: " + e.getMessage());
        }
    }

    private String findCascadeFile(String filename) {
        String[] searchPaths = {
            "models/opencv/" + filename,
            "models/" + filename,
            System.getProperty("user.dir") + "/models/opencv/" + filename,
            System.getProperty("user.dir") + "/models/" + filename
        };

        for (String path : searchPaths) {
            if (new File(path).exists()) return path;
        }
        return null;
    }

    public Map<String, Object> analyzeImage(byte[] imageData, Map<String, Object> context) {
        Map<String, Object> result = new HashMap<>();
        long startTime = System.currentTimeMillis();

        if (!initialized.get()) {
            return createFallbackResult("OpenCV未初始化");
        }

        try {
            Mat mat = imdecode(imageData);
            if (mat.empty()) {
                result.put("status", "ERROR");
                result.put("message", "无法解码图像数据");
                return result;
            }

            List<Map<String, Object>> detectedObjects = new ArrayList<>();
            List<Map<String, Object>> dangerAlerts = new ArrayList<>();

            detectColorRegions(mat, detectedObjects);
            detectLiquidLevels(mat, detectedObjects);
            detectTiltAngles(mat, detectedObjects, dangerAlerts);
            detectProximityIssues(detectedObjects, dangerAlerts, context, mat.cols(), mat.rows());

            long elapsed = System.currentTimeMillis() - startTime;

            result.put("status", "OK");
            result.put("detectedObjects", detectedObjects);
            result.put("dangerAlerts", dangerAlerts);
            result.put("objectCount", detectedObjects.size());
            result.put("dangerCount", dangerAlerts.size());
            result.put("processingTimeMs", elapsed);
            result.put("engine", "opencv");
            result.put("imageSize", Map.of("width", mat.cols(), "height", mat.rows()));

            mat.release();

        } catch (Exception e) {
            result.put("status", "ERROR");
            result.put("message", e.getMessage());
            result.put("engine", "opencv-fallback");
        }

        return result;
    }

    private Mat imdecode(byte[] imageData) {
        return Imgcodecs.imdecode(new MatOfByte(imageData), Imgcodecs.IMREAD_COLOR);
    }

    private void detectColorRegions(Mat mat, List<Map<String, Object>> detectedObjects) {
        Mat hsv = new Mat();
        Imgproc.cvtColor(mat, hsv, Imgproc.COLOR_BGR2HSV);

        detectColorRange(hsv, "acid_yellow", new Scalar(20, 100, 100), new Scalar(35, 255, 255), detectedObjects);
        detectColorRange(hsv, "base_pink", new Scalar(150, 50, 100), new Scalar(180, 255, 255), detectedObjects);
        detectColorRange(hsv, "copper_blue", new Scalar(90, 100, 100), new Scalar(110, 255, 255), detectedObjects);
        detectColorRange(hsv, "iron_brown", new Scalar(10, 100, 50), new Scalar(20, 255, 200), detectedObjects);
        detectColorRange(hsv, "permanganate_purple", new Scalar(130, 50, 50), new Scalar(160, 255, 255), detectedObjects);
        detectColorRange(hsv, "chlorine_green", new Scalar(35, 50, 50), new Scalar(80, 255, 255), detectedObjects);

        hsv.release();
    }

    private void detectColorRange(Mat hsv, String colorName, Scalar lower, Scalar upper,
                                   List<Map<String, Object>> detectedObjects) {
        Mat mask = new Mat();
        Core.inRange(hsv, lower, upper, mask);

        List<MatOfPoint> contours = new ArrayList<>();
        Mat hierarchy = new Mat();
        Imgproc.findContours(mask, contours, hierarchy, Imgproc.RETR_EXTERNAL, Imgproc.CHAIN_APPROX_SIMPLE);

        for (MatOfPoint contour : contours) {
            double area = Imgproc.contourArea(contour);

            if (area > 500) {
                Rect boundingRect = Imgproc.boundingRect(contour);
                Map<String, Object> obj = new HashMap<>();
                obj.put("type", "color_region");
                obj.put("colorName", colorName);
                obj.put("area", area);
                obj.put("boundingBox", Map.of(
                    "x", boundingRect.x,
                    "y", boundingRect.y,
                    "width", boundingRect.width,
                    "height", boundingRect.height
                ));
                obj.put("centerX", boundingRect.x + boundingRect.width / 2.0);
                obj.put("centerY", boundingRect.y + boundingRect.height / 2.0);
                obj.put("confidence", Math.min(area / 5000.0, 1.0));

                String chemical = inferChemicalFromColor(colorName);
                if (chemical != null) {
                    obj.put("inferredChemical", chemical);
                }

                detectedObjects.add(obj);
            }
            contour.release();
        }

        mask.release();
        hierarchy.release();
    }

    private String inferChemicalFromColor(String colorName) {
        return switch (colorName) {
            case "acid_yellow" -> "可能含铁离子(Fe³⁺)或铬酸根";
            case "base_pink" -> "酚酞遇碱变红（碱性溶液）";
            case "copper_blue" -> "硫酸铜溶液(CuSO₄)";
            case "iron_brown" -> "氢氧化铁沉淀(Fe(OH)₃)";
            case "permanganate_purple" -> "高锰酸钾溶液(KMnO₄)";
            case "chlorine_green" -> "氯气(Cl₂)或铜盐溶液";
            default -> null;
        };
    }

    private void detectLiquidLevels(Mat mat, List<Map<String, Object>> detectedObjects) {
        Mat gray = new Mat();
        Imgproc.cvtColor(mat, gray, Imgproc.COLOR_BGR2GRAY);
        Imgproc.GaussianBlur(gray, gray, new Size(5, 5), 0);

        Mat edges = new Mat();
        Imgproc.Canny(gray, edges, 50, 150);

        Mat lines = new Mat();
        Imgproc.HoughLinesP(edges, lines, 1, Math.PI / 180, 50, 30, 10);

        int horizontalLineCount = 0;
        for (int i = 0; i < lines.rows(); i++) {
            double[] data = lines.get(i, 0);
            double angle = Math.abs(Math.atan2(data[3] - data[1], data[2] - data[0]) * 180 / Math.PI);
            if (angle < 10 || angle > 170) {
                horizontalLineCount++;
            }
        }

        if (horizontalLineCount > 0) {
            Map<String, Object> liquidLevel = new HashMap<>();
            liquidLevel.put("type", "liquid_level");
            liquidLevel.put("horizontalLines", horizontalLineCount);
            liquidLevel.put("confidence", Math.min(horizontalLineCount / 5.0, 1.0));
            detectedObjects.add(liquidLevel);
        }

        gray.release();
        edges.release();
        lines.release();
    }

    private void detectTiltAngles(Mat mat, List<Map<String, Object>> detectedObjects,
                                   List<Map<String, Object>> dangerAlerts) {
        Mat gray = new Mat();
        Imgproc.cvtColor(mat, gray, Imgproc.COLOR_BGR2GRAY);

        Mat edges = new Mat();
        Imgproc.Canny(gray, edges, 50, 150);

        Mat lines = new Mat();
        Imgproc.HoughLinesP(edges, lines, 1, Math.PI / 180, 80, 50, 10);

        for (int i = 0; i < lines.rows(); i++) {
            double[] data = lines.get(i, 0);
            double angle = Math.abs(Math.atan2(data[3] - data[1], data[2] - data[0]) * 180 / Math.PI);

            if (angle > DANGER_THRESHOLDS.get("tilt_angle_warning") && angle < 90) {
                Map<String, Object> tiltInfo = new HashMap<>();
                tiltInfo.put("type", "tilt_detection");
                tiltInfo.put("angle", angle);
                tiltInfo.put("isDangerous", angle > DANGER_THRESHOLDS.get("tilt_angle_critical"));

                if (angle > DANGER_THRESHOLDS.get("tilt_angle_critical")) {
                    Map<String, Object> alert = new HashMap<>();
                    alert.put("level", "CRITICAL");
                    alert.put("type", "excessive_tilt");
                    alert.put("angle", angle);
                    alert.put("message", "容器倾斜角度过大(" + String.format("%.1f", angle) + "°)，可能导致液体溢出！");
                    dangerAlerts.add(alert);
                } else if (angle > DANGER_THRESHOLDS.get("tilt_angle_warning")) {
                    Map<String, Object> alert = new HashMap<>();
                    alert.put("level", "WARNING");
                    alert.put("type", "tilt_warning");
                    alert.put("angle", angle);
                    alert.put("message", "容器倾斜中(" + String.format("%.1f", angle) + "°)，注意控制倒液速度");
                    dangerAlerts.add(alert);
                }

                detectedObjects.add(tiltInfo);
            }
        }

        gray.release();
        edges.release();
        lines.release();
    }

    private void detectProximityIssues(List<Map<String, Object>> detectedObjects,
                                        List<Map<String, Object>> dangerAlerts,
                                        Map<String, Object> context,
                                        int frameWidth,
                                        int frameHeight) {
        if (context == null) return;

        // Pixel-space object centers cannot be compared with VR-world hand
        // coordinates. A proximity warning is valid only when the client has
        // supplied the hand position from this same camera image, normalized
        // to [0, 1]. This keeps an uncalibrated external camera from creating
        // false safety alerts.
        Double handImageX = toDouble(context.get("handImageX"));
        Double handImageY = toDouble(context.get("handImageY"));

        if (handImageX == null || handImageY == null ||
                handImageX < 0.0 || handImageX > 1.0 ||
                handImageY < 0.0 || handImageY > 1.0 ||
                frameWidth <= 0 || frameHeight <= 0) return;

        for (Map<String, Object> obj : detectedObjects) {
            if (!obj.containsKey("centerX") || !obj.containsKey("centerY")) continue;

            Double centerX = toDouble(obj.get("centerX"));
            Double centerY = toDouble(obj.get("centerY"));
            if (centerX == null || centerY == null) continue;

            double objectImageX = centerX / frameWidth;
            double objectImageY = centerY / frameHeight;
            double dist = Math.hypot(handImageX - objectImageX, handImageY - objectImageY);

            obj.put("normalizedDistanceToHand", dist);

            if (dist < DANGER_THRESHOLDS.get("proximity_danger")) {
                Map<String, Object> alert = new HashMap<>();
                alert.put("level", "WARNING");
                alert.put("type", "proximity_alert");
                alert.put("distance", dist);
                alert.put("message", "手部接近危险区域");
                dangerAlerts.add(alert);
            }
        }
    }

    public Map<String, Object> analyzeFrame(byte[] frameData, int width, int height,
                                             Map<String, Object> vrContext) {
        Map<String, Object> result = new HashMap<>();
        long startTime = System.currentTimeMillis();

        if (!initialized.get()) {
            return createFallbackResult("OpenCV未初始化");
        }

        try {
            Mat frame = Imgcodecs.imdecode(new MatOfByte(frameData), Imgcodecs.IMREAD_COLOR);
            if (frame.empty()) {
                result.put("status", "ERROR");
                result.put("message", "无法解码帧图像数据");
                return result;
            }

            Map<String, Object> analysis = new HashMap<>();

            Scalar meanColor = Core.mean(frame);
            analysis.put("meanColor", Map.of(
                "b", meanColor.val[0],
                "g", meanColor.val[1],
                "r", meanColor.val[2]
            ));

            Mat gray = new Mat();
            Imgproc.cvtColor(frame, gray, Imgproc.COLOR_BGR2GRAY);
            double brightness = Core.mean(gray).val[0];
            analysis.put("brightness", brightness);

            if (brightness > 200) {
                analysis.put("alert", "检测到强光，可能是反应发光或火焰");
            } else if (brightness < 30) {
                analysis.put("alert", "环境过暗，可能影响视觉检测");
            }

            Mat hsvFrame = new Mat();
            Imgproc.cvtColor(frame, hsvFrame, Imgproc.COLOR_BGR2HSV);

            Map<String, Double> colorDistribution = analyzeColorDistribution(hsvFrame);
            analysis.put("colorDistribution", colorDistribution);

            String detectedReaction = inferReactionFromColors(colorDistribution);
            if (detectedReaction != null) {
                analysis.put("detectedReaction", detectedReaction);
            }

            frame.release();
            gray.release();
            hsvFrame.release();

            long elapsed = System.currentTimeMillis() - startTime;
            result.put("status", "OK");
            result.put("analysis", analysis);
            result.put("processingTimeMs", elapsed);
            result.put("engine", "opencv");

        } catch (Exception e) {
            result.put("status", "ERROR");
            result.put("message", e.getMessage());
        }

        return result;
    }

    private Map<String, Double> analyzeColorDistribution(Mat hsv) {
        Map<String, Double> distribution = new HashMap<>();
        int totalPixels = hsv.rows() * hsv.cols();

        String[] colorNames = {"red", "orange", "yellow", "green", "cyan", "blue", "purple", "pink", "white", "black"};
        Scalar[][] ranges = {
            {new Scalar(0, 50, 50), new Scalar(10, 255, 255)},
            {new Scalar(10, 50, 50), new Scalar(20, 255, 255)},
            {new Scalar(20, 50, 50), new Scalar(35, 255, 255)},
            {new Scalar(35, 50, 50), new Scalar(80, 255, 255)},
            {new Scalar(80, 50, 50), new Scalar(100, 255, 255)},
            {new Scalar(100, 50, 50), new Scalar(130, 255, 255)},
            {new Scalar(130, 50, 50), new Scalar(170, 255, 255)},
            {new Scalar(160, 30, 80), new Scalar(180, 160, 255)},
            {new Scalar(0, 0, 200), new Scalar(180, 30, 255)},
            {new Scalar(0, 0, 0), new Scalar(180, 255, 50)}
        };

        for (int i = 0; i < colorNames.length; i++) {
            Mat mask = new Mat();
            Core.inRange(hsv, ranges[i][0], ranges[i][1], mask);
            int count = Core.countNonZero(mask);
            distribution.put(colorNames[i], (double) count / totalPixels);
            mask.release();
        }

        return distribution;
    }

    private String inferReactionFromColors(Map<String, Double> colorDistribution) {
        if (colorDistribution.getOrDefault("pink", 0.0) > 0.05) {
            return "酚酞遇碱变红（碱性溶液检测）";
        }
        if (colorDistribution.getOrDefault("blue", 0.0) > 0.15) {
            return "检测到蓝色，可能为铜盐溶液";
        }
        if (colorDistribution.getOrDefault("green", 0.0) > 0.1) {
            return "检测到绿色，可能为氯气或镍盐";
        }
        if (colorDistribution.getOrDefault("orange", 0.0) > 0.1) {
            return "检测到橙色，可能为铬酸根或溴水";
        }
        if (colorDistribution.getOrDefault("purple", 0.0) > 0.08) {
            return "检测到紫色，可能为高锰酸钾溶液";
        }
        return null;
    }

    private Double toDouble(Object val) {
        if (val instanceof Number) return ((Number) val).doubleValue();
        if (val instanceof String) {
            try { return Double.parseDouble((String) val); } catch (Exception e) { return null; }
        }
        return null;
    }

    private Map<String, Object> createFallbackResult(String reason) {
        Map<String, Object> result = new HashMap<>();
        result.put("status", "FALLBACK");
        result.put("engine", "fallback");
        result.put("message", "OpenCV未初始化: " + reason);
        result.put("detectedObjects", Collections.emptyList());
        result.put("dangerAlerts", Collections.emptyList());
        return result;
    }

    public boolean isInitialized() {
        return initialized.get();
    }

    public Map<String, Object> getStatus() {
        Map<String, Object> status = new HashMap<>();
        status.put("engine", "opencv");
        status.put("initialized", initialized.get());
        status.put("version", Core.VERSION);
        status.put("faceCascadeLoaded", faceCascade != null && !faceCascade.empty());
        return status;
    }
}
