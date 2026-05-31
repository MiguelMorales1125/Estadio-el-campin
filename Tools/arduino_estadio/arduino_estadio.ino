#include <Wire.h>
#include <LiquidCrystal_I2C.h>

// === PIN ASSIGNMENTS ===
// IR sensors (F26 modules)
#define PIN_IR_LEFT  2
#define PIN_IR_RIGHT 4

// LEDs (lights)
#define PIN_LED_LEFT  7
#define PIN_LED_RIGHT 6

// Buzzers
#define PIN_BUZZER_LEFT  5
#define PIN_BUZZER_RIGHT 3

// LDR photocell
#define PIN_LDR A2

// LCD I2C: SDA=A4, SCL=A5 (hardware I2C pins)
LiquidCrystal_I2C lcd(0x27, 16, 2);

// === STATE ===
uint8_t irLeftState = LOW;
uint8_t irRightState = LOW;
uint8_t lastIrLeftState = LOW;
uint8_t lastIrRightState = LOW;
unsigned long lastIrLeftTriggerMs = 0;
unsigned long lastIrRightTriggerMs = 0;
const unsigned long IR_COOLDOWN_MS = 4000;

enum LcdMode { LCD_SCORES, LCD_GOAL, LCD_MATCH_END, LCD_CUSTOM, LCD_EMPTY };
LcdMode currentLcdMode = LCD_EMPTY;
String lcdTeamLeft = "";
String lcdTeamRight = "";
int lcdScoreLeft = 0;
int lcdScoreRight = 0;
String lcdGoalSide = "";
String lcdCustomText = "";

void setup() {
    Serial.begin(9600);
    while (!Serial) { }

    // IR sensors
    pinMode(PIN_IR_LEFT, INPUT);
    pinMode(PIN_IR_RIGHT, INPUT);

    // LEDs
    pinMode(PIN_LED_LEFT, OUTPUT);
    pinMode(PIN_LED_RIGHT, OUTPUT);
    digitalWrite(PIN_LED_LEFT, LOW);
    digitalWrite(PIN_LED_RIGHT, LOW);

    // Buzzers
    pinMode(PIN_BUZZER_LEFT, OUTPUT);
    pinMode(PIN_BUZZER_RIGHT, OUTPUT);
    noTone(PIN_BUZZER_LEFT);
    noTone(PIN_BUZZER_RIGHT);

    // LCD
    lcd.init();
    lcd.backlight();
    lcd.clear();

    sendInventory();
}

void loop() {
    processSerial();
    readIrSensor(PIN_IR_LEFT, "IR_LEFT", irLeftState, lastIrLeftState, lastIrLeftTriggerMs);
    readIrSensor(PIN_IR_RIGHT, "IR_RIGHT", irRightState, lastIrRightState, lastIrRightTriggerMs);
    readLdr();
    delay(50);
}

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

void processSerial() {
    if (Serial.available() == 0) return;
    String line = Serial.readStringUntil('\n');
    line.trim();
    if (line.length() == 0) return;

    if (line == "REQUEST_INVENTORY") {
        sendInventory();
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
        lcdTeamLeft = getField(line, 1);
        lcdTeamRight = getField(line, 2);
        currentLcdMode = LCD_SCORES;
        renderLcd();
    }
    else if (line.startsWith("LCD_SCORES:")) {
        lcdScoreLeft = getField(line, 1).toInt();
        lcdScoreRight = getField(line, 2).toInt();
        currentLcdMode = LCD_SCORES;
        renderLcd();
    }
    else if (line.startsWith("LCD_GOAL:")) {
        lcdGoalSide = line.substring(9);
        currentLcdMode = LCD_GOAL;
        renderLcd();
    }
    else if (line == "LCD_MATCH_END") {
        currentLcdMode = LCD_MATCH_END;
        renderLcd();
    }
    else if (line == "LCD_EMPTY") {
        currentLcdMode = LCD_EMPTY;
        lcd.clear();
    }
    else if (line.startsWith("LCD_CUSTOM:")) {
        lcdCustomText = line.substring(11);
        currentLcdMode = LCD_CUSTOM;
        renderLcd();
    }
}

void sendInventory() {
    Serial.print("INVENTORY:");
    Serial.print("SENSOR:IR_LEFT:");  Serial.print(PIN_IR_LEFT); Serial.print(",");
    Serial.print("SENSOR:IR_RIGHT:"); Serial.print(PIN_IR_RIGHT); Serial.print(",");
    Serial.print("SENSOR:LDR:");      Serial.print(PIN_LDR);      Serial.print(",");
    Serial.print("LED:LED_LEFT:");    Serial.print(PIN_LED_LEFT);  Serial.print(",");
    Serial.print("LED:LED_RIGHT:");   Serial.print(PIN_LED_RIGHT); Serial.print(",");
    Serial.print("ACTUATOR:BUZZER_LEFT:");  Serial.print(PIN_BUZZER_LEFT);  Serial.print(",");
    Serial.print("ACTUATOR:BUZZER_RIGHT:"); Serial.print(PIN_BUZZER_RIGHT); Serial.print(",");
    Serial.print("ACTUATOR:LCD:0");
    Serial.println();
}

void setLed(int pin, uint8_t state) {
    if (pin == PIN_LED_LEFT || pin == PIN_LED_RIGHT) {
        digitalWrite(pin, state);
    }
}

void readIrSensor(uint8_t pin, const char* name,
                   uint8_t& currentState, uint8_t& lastState,
                   unsigned long& lastTriggerMs) {
    currentState = digitalRead(pin);

    if (currentState != lastState) {
        delay(50);
        currentState = digitalRead(pin);
    }

    if (currentState == HIGH && lastState == LOW) {
        Serial.print("SENSOR_TRIGGER:");
        Serial.println(name);
    }

    lastState = currentState;
}

void readLdr() {
    int value = analogRead(PIN_LDR);
    Serial.print("LDR_READ:");
    Serial.println(value);
}

void printCentered(int row, String text) {
    int padding = (16 - text.length()) / 2;
    if (padding < 0) padding = 0;
    lcd.setCursor(padding, row);
    lcd.print(text);
}

void renderLcd() {
    lcd.clear();
    switch (currentLcdMode) {
        case LCD_SCORES: {
            String teamsLine = lcdTeamLeft + " - " + lcdTeamRight;
            String scoresLine = String(lcdScoreLeft) + "   -   " + String(lcdScoreRight);
            printCentered(0, teamsLine);
            printCentered(1, scoresLine);
            break;
        }
        case LCD_GOAL: {
            String teamName = (lcdGoalSide == "LEFT") ? lcdTeamLeft : lcdTeamRight;
            printCentered(0, "GOOOOOL de");
            printCentered(1, teamName);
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
