#include <Wire.h>
#include <LiquidCrystal_I2C.h>

#define PIN_IR_HOME  2
#define PIN_IR_AWAY  4
#define PIN_LED_HOME  7
#define PIN_LED_AWAY  6
#define PIN_BUZZER_HOME  5
#define PIN_BUZZER_AWAY  3
#define PIN_LDR A2

LiquidCrystal_I2C lcd(0x27, 16, 2);

uint8_t irHomeState = HIGH;
uint8_t irAwayState = HIGH;
uint8_t lastIrHomeState = HIGH;
uint8_t lastIrAwayState = HIGH;

enum LcdMode { LCD_SCORES, LCD_GOAL, LCD_MATCH_END, LCD_CUSTOM, LCD_EMPTY };
LcdMode currentLcdMode = LCD_EMPTY;
String lcdTeamHome = "";
String lcdTeamAway = "";
int lcdScoreHome = 0;
int lcdScoreAway = 0;
String lcdGoalSide = "";
String lcdCustomText = "";

bool celebrating = false;
unsigned long celebrationStartMs = 0;
const unsigned long CELEBRATION_DURATION_MS = 4000;
unsigned long blinkToggleMs = 0;
bool blinkState = false;
String celebrationSide = "";

unsigned long lastLdrReadMs = 0;
const unsigned long LDR_COOLDOWN_MS = 1000;
const int LDR_DARK_THRESHOLD = 300;
int ldrThreshold = LDR_DARK_THRESHOLD;
bool isDark = false;

unsigned long lastIrHomeTriggerMs = 0;
unsigned long lastIrAwayTriggerMs = 0;
const unsigned long IR_COOLDOWN_MS = 3000;

unsigned long melodyStartMs = 0;
int melodyStep = 0;

unsigned long scrollUpdateMs = 0;
int scrollOffset = 0;

String getField(String line, int fieldIndex) {
    int start = 0;
    for (int i = 0; i < fieldIndex; i++) {
        start = line.indexOf(':', start);
        if (start == -1) return "";
        start++;
    }
    int end = line.indexOf(':', start);
    if (end == -1) return line.substring(start);
    return line.substring(start, end);
}

void setup() {
    Serial.begin(9600);
    while (!Serial) { }

    pinMode(PIN_IR_HOME, INPUT_PULLUP);
    pinMode(PIN_IR_AWAY, INPUT_PULLUP);
    pinMode(PIN_LED_HOME, OUTPUT);
    pinMode(PIN_LED_AWAY, OUTPUT);
    digitalWrite(PIN_LED_HOME, LOW);
    digitalWrite(PIN_LED_AWAY, LOW);
    pinMode(PIN_BUZZER_HOME, OUTPUT);
    pinMode(PIN_BUZZER_AWAY, OUTPUT);
    digitalWrite(PIN_BUZZER_HOME, LOW);
    digitalWrite(PIN_BUZZER_AWAY, LOW);

    lcd.init();
    lcd.backlight();
    lcd.clear();

    delay(500);
    sendInventory();
}

void loop() {
    processSerial();
    readIrSensor(PIN_IR_HOME, "IR_HOME", irHomeState, lastIrHomeState, lastIrHomeTriggerMs);
    readIrSensor(PIN_IR_AWAY, "IR_AWAY", irAwayState, lastIrAwayState, lastIrAwayTriggerMs);
    readLdr();
    applyLdrLighting();
    updateCelebration();
    updateScrolling();
    delay(50);
}

void processSerial() {
    if (Serial.available() == 0) return;
    String line = Serial.readStringUntil('\n');
    line.trim();
    if (line.length() == 0) return;

    if (line == "REQUEST_INVENTORY") {
        sendInventory();
    }
    else if (line.startsWith("SET_LDR_THRESHOLD:")) {
        ldrThreshold = line.substring(18).toInt();
    }
    else if (line.startsWith("LED_ON:")) {
        int pin = getField(line, 1).toInt();
        setLed(pin, HIGH);
    }
    else if (line.startsWith("LED_OFF:")) {
        int pin = getField(line, 1).toInt();
        setLed(pin, LOW);
    }
    else if (line.startsWith("BUZZER_ON:")) {
        int pin = getField(line, 1).toInt();
        digitalWrite(pin, HIGH);
    }
    else if (line.startsWith("BUZZER_OFF:")) {
        int pin = getField(line, 1).toInt();
        digitalWrite(pin, LOW);
    }
    else if (line.startsWith("BUZZER_TONE:")) {
        int pin = getField(line, 1).toInt();
        int hz = getField(line, 2).toInt();
        if (hz > 0) {
            tone(pin, hz);
        } else {
            noTone(pin);
        }
    }
    else if (line.startsWith("BUZZER_NO_TONE:")) {
        int pin = getField(line, 1).toInt();
        noTone(pin);
    }
    else if (line.startsWith("LCD_TEAMS:")) {
        lcdTeamHome = getField(line, 1);
        lcdTeamAway = getField(line, 2);
        currentLcdMode = LCD_SCORES;
        renderLcd();
    }
    else if (line.startsWith("LCD_SCORES:")) {
        lcdScoreHome = getField(line, 1).toInt();
        lcdScoreAway = getField(line, 2).toInt();
        currentLcdMode = LCD_SCORES;
        renderLcd();
    }
    else if (line.startsWith("LCD_GOAL:")) {
        lcdGoalSide = line.substring(9);
        currentLcdMode = LCD_GOAL;
        renderLcd();
    }
    else if (line.startsWith("CELEBRATE:")) {
        celebrationSide = line.substring(10);
        startCelebration();
    }
    else if (line == "LCD_MATCH_END") {
        stopCelebration();
        currentLcdMode = LCD_MATCH_END;
        renderLcd();
    }
    else if (line == "LCD_EMPTY") {
        stopCelebration();
        currentLcdMode = LCD_EMPTY;
        lcd.clear();
    }
    else if (line.startsWith("LCD_CUSTOM:")) {
        lcdCustomText = line.substring(11);
        stopCelebration();
        currentLcdMode = LCD_CUSTOM;
        renderLcd();
    }
}

void sendInventory() {
    Serial.print("INVENTORY:");
    Serial.print("SENSOR:IR_HOME:");  Serial.print(PIN_IR_HOME); Serial.print(",");
    Serial.print("SENSOR:IR_AWAY:");  Serial.print(PIN_IR_AWAY); Serial.print(",");
    Serial.print("SENSOR:LDR:");      Serial.print(PIN_LDR);     Serial.print(",");
    Serial.print("LED:LED_HOME:");    Serial.print(PIN_LED_HOME);  Serial.print(",");
    Serial.print("LED:LED_AWAY:");    Serial.print(PIN_LED_AWAY);  Serial.print(",");
    Serial.print("ACTUATOR:BUZZER_HOME:");  Serial.print(PIN_BUZZER_HOME);  Serial.print(",");
    Serial.print("ACTUATOR:BUZZER_AWAY:");  Serial.print(PIN_BUZZER_AWAY);  Serial.print(",");
    Serial.print("ACTUATOR:LCD:0");
    Serial.println();
}

void setLed(int pin, uint8_t state) {
    if (pin == PIN_LED_HOME || pin == PIN_LED_AWAY) {
        digitalWrite(pin, state);
    }
}

void readIrSensor(uint8_t pin, const char* name,
                   uint8_t& currentState, uint8_t& lastState,
                   unsigned long& lastTriggerMs) {
    currentState = digitalRead(pin);
    if (currentState == LOW && lastState == HIGH) {
        unsigned long now = millis();
        if (now - lastTriggerMs >= IR_COOLDOWN_MS) {
            Serial.print("SENSOR_TRIGGER:");
            Serial.println(name);
            lastTriggerMs = now;
        }
    }
    lastState = currentState;
}

void readLdr() {
    unsigned long now = millis();
    if (now - lastLdrReadMs < LDR_COOLDOWN_MS) return;
    lastLdrReadMs = now;
    int value = analogRead(PIN_LDR);
    isDark = (value > ldrThreshold);
    Serial.print("LDR_READ:");
    Serial.println(value);
}

void applyLdrLighting() {
    if (celebrating) return;
    if (isDark) {
        digitalWrite(PIN_LED_HOME, HIGH);
        digitalWrite(PIN_LED_AWAY, HIGH);
    } else {
        digitalWrite(PIN_LED_HOME, LOW);
        digitalWrite(PIN_LED_AWAY, LOW);
    }
}

void printScrolling(int row, String text, int col) {
    if (text.length() <= 16) {
        lcd.setCursor(col, row);
        lcd.print(text);
        return;
    }
    int offset = scrollOffset % text.length();
    String display = text.substring(offset) + "   " + text.substring(0, offset);
    lcd.setCursor(0, row);
    lcd.print(display.substring(0, 16));
}

void printCentered(int row, String text) {
    if (text.length() <= 16) {
        int padding = (16 - text.length()) / 2;
        if (padding < 0) padding = 0;
        lcd.setCursor(padding, row);
        lcd.print(text);
        return;
    }
    printScrolling(row, text, 0);
}

void updateScrolling() {
    bool needsScroll = false;
    if (currentLcdMode == LCD_SCORES) {
        String teamsLine = lcdTeamHome + " - " + lcdTeamAway;
        needsScroll = teamsLine.length() > 16;
    } else if (currentLcdMode == LCD_GOAL) {
        String teamName = (lcdGoalSide == "HOME") ? lcdTeamHome : lcdTeamAway;
        needsScroll = teamName.length() > 14;
    }

    if (!needsScroll) {
        scrollOffset = 0;
        return;
    }

    unsigned long now = millis();
    if (now - scrollUpdateMs >= 300) {
        scrollUpdateMs = now;
        scrollOffset++;
        renderLcdContent();
    }
}

void renderLcd() {
    lcd.clear();
    renderLcdContent();
}

void renderLcdContent() {
    switch (currentLcdMode) {
        case LCD_SCORES: {
            String teamsLine = lcdTeamHome + " - " + lcdTeamAway;
            String scoresLine = String(lcdScoreHome) + "   -   " + String(lcdScoreAway);
            printScrolling(0, teamsLine, 0);
            printCentered(1, scoresLine);
            break;
        }
        case LCD_GOAL: {
            String teamName = (lcdGoalSide == "HOME") ? lcdTeamHome : lcdTeamAway;
            printCentered(0, "GOOOOOL de");
            if (teamName.length() <= 14) {
                printCentered(1, teamName);
            } else {
                printScrolling(1, teamName, 0);
            }
            break;
        }
        case LCD_MATCH_END: {
            printCentered(0, "Partido");
            printCentered(1, "terminado");
            break;
        }
        case LCD_CUSTOM: {
            printCentered(0, lcdCustomText);
            break;
        }
        case LCD_EMPTY:
        default:
            lcd.clear();
            break;
    }
}

void startCelebration() {
    celebrating = true;
    celebrationStartMs = millis();
    blinkToggleMs = millis();
    blinkState = false;
    melodyStartMs = millis();
    melodyStep = 0;
    lcdGoalSide = celebrationSide;
    currentLcdMode = LCD_GOAL;
    renderLcd();

    int ledPin = (celebrationSide == "HOME") ? PIN_LED_HOME : PIN_LED_AWAY;
    digitalWrite(ledPin, HIGH);
}

void stopCelebration() {
    celebrating = false;
    noTone(PIN_BUZZER_HOME);
    noTone(PIN_BUZZER_AWAY);
}

void updateCelebration() {
    if (!celebrating) return;

    unsigned long now = millis();

    if (now - celebrationStartMs >= CELEBRATION_DURATION_MS) {
        stopCelebration();
        currentLcdMode = LCD_SCORES;
        renderLcd();
        return;
    }

    int buzzerPin = (celebrationSide == "HOME") ? PIN_BUZZER_HOME : PIN_BUZZER_AWAY;

    if (melodyStep < 4 && now - melodyStartMs >= (unsigned long)(melodyStep * 150)) {
        int melody[] = {523, 659, 784, 1047};
        tone(buzzerPin, melody[melodyStep]);
        melodyStep++;
    }
    else if (melodyStep >= 4 && now - blinkToggleMs >= 150) {
        blinkToggleMs = now;
        blinkState = !blinkState;

        int ledPin = (celebrationSide == "HOME") ? PIN_LED_HOME : PIN_LED_AWAY;

        digitalWrite(ledPin, blinkState ? HIGH : LOW);

        if (blinkState) {
            tone(buzzerPin, 880);
        } else {
            tone(buzzerPin, 660);
        }
    }
}
