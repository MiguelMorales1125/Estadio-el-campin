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

// LDR photocell (F21 module)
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

// LCD state
enum LcdMode { LCD_SCORES, LCD_GOAL, LCD_MATCH_END, LCD_CUSTOM, LCD_EMPTY };
LcdMode currentLcdMode = LCD_EMPTY;
int lcdScoreLeft = 0;
int lcdScoreRight = 0;
String lcdGoalTeam = "";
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

void processSerial() {
    if (Serial.available() == 0) return;
    String line = Serial.readStringUntil('\n');
    line.trim();
    if (line.length() == 0) return;

    if (line == "REQUEST_INVENTORY") {
        sendInventory();
    }
    else if (line.startsWith("LED_ON:")) {
        int pin = line.substring(7).toInt();
        setLed(pin, HIGH);
    }
    else if (line.startsWith("LED_OFF:")) {
        int pin = line.substring(8).toInt();
        setLed(pin, LOW);
    }
    else if (line.startsWith("BUZZER_TONE:")) {
        // BUZZER_TONE:<pin>:<hz>
        int firstColon = line.indexOf(':');
        int secondColon = line.indexOf(':', firstColon + 1);
        int pin = line.substring(firstColon + 1, secondColon).toInt();
        int hz = line.substring(secondColon + 1).toInt();
        if (hz > 0) {
            tone(pin, hz);
        } else {
            noTone(pin);
        }
    }
    else if (line.startsWith("BUZZER_NO_TONE:")) {
        int pin = line.substring(15).toInt();
        noTone(pin);
    }
    else if (line.startsWith("LCD_SCORES:")) {
        // LCD_SCORES:<left>:<right>
        int firstColon = line.indexOf(':');
        int secondColon = line.indexOf(':', firstColon + 1);
        lcdScoreLeft = line.substring(firstColon + 1, secondColon).toInt();
        lcdScoreRight = line.substring(secondColon + 1).toInt();
        currentLcdMode = LCD_SCORES;
        renderLcd();
    }
    else if (line.startsWith("LCD_GOAL:")) {
        // LCD_GOAL:<team name>
        lcdGoalTeam = line.substring(9);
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
        // LCD_CUSTOM:<text>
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

    unsigned long now = millis();
    if (currentState == HIGH && lastState == LOW) {
        if (now - lastTriggerMs >= IR_COOLDOWN_MS) {
            Serial.print("SENSOR_TRIGGER:");
            Serial.println(name);
            lastTriggerMs = now;
        }
    }

    lastState = currentState;
}

void readLdr() {
    int value = analogRead(PIN_LDR);
    Serial.print("LDR_READ:");
    Serial.println(value);
}

void renderLcd() {
    lcd.clear();
    switch (currentLcdMode) {
        case LCD_SCORES: {
            String scoreStr = String(lcdScoreLeft) + " - " + String(lcdScoreRight);
            lcd.setCursor(0, 0);
            lcd.print(scoreStr);
            break;
        }
        case LCD_GOAL: {
            lcd.setCursor(0, 0);
            lcd.print("GOOOOOL de");
            lcd.setCursor(0, 1);
            lcd.print(lcdGoalTeam);
            break;
        }
        case LCD_MATCH_END: {
            lcd.setCursor(0, 0);
            lcd.print("Partido");
            lcd.setCursor(0, 1);
            lcd.print("terminado");
            break;
        }
        case LCD_CUSTOM: {
            lcd.setCursor(0, 0);
            lcd.print(lcdCustomText);
            break;
        }
        case LCD_EMPTY:
        default:
            lcd.clear();
            break;
    }
}
