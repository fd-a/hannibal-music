// VinylPlayer: every calibration and physics constant lives here (points, relative to the chassis' top-left corner).
// Measured by prep_assets.py from the source photos (assets/geometry.json); edit and reload to fine-tune.
window.VP_CONFIG = {
  CALIBRATION_MODE: false,          // true = draggable cross-hairs for PLATTER_CENTER and ARM_PIVOT with live read-outs

  BASE_SIZE: [344, 267.18],         // chassis as drawn
  STAGE: [360, 301],                // chassis + caption area
  PAD: 20,                          // empty margin around the stage so the soft shadow is never cut at the window edge (macOS);
                                    // the app lets clicks through everywhere outside the chassis and caption
  PLATTER_CENTER: [136.38, 133.78],
  STROBE_R: 125.5,
  STROBE_LAMP: [34.88, 205.95],     // neon lamp under the strobe dots; glows only while the platter turns
  RECORD_R: 114.16, RECORD_IMG: 233.94, LABEL_R: 37.69,

  ARM_PIVOT: [286.3, 68.84],        // vertical bearing of the gimbal
  ARM_IMG: [181.95, 242.6], ARM_ORIGIN: [126.88, 64.97],   // tonearm image size and the pivot inside it
  STYLUS: [-109.61, 135.51],        // needle tip relative to the pivot, arm image unrotated
  ARM_TUBE: [[-5.79, 15.06], [-12.11, 29.8], [-19.48, 57.17], [-26.22, 80.34], [-34.22, 96.13], [-46.86, 105.61],
             [-63.7, 112.56], [-84.76, 120.35], [-103.71, 129.83], [-112.14, 136.14]],   // centre line, for grabbing the arm
  REST_ANGLE: -30,                  // arm in its rest clip
  START_ANGLE: -10.5,               // stylus on the lead-in groove (r ≈ 146 mm)
  END_ANGLE: 12.5,                  // stylus at the run-out groove (r ≈ 60 mm)
  HOLD_CUE_ON_PAUSE: false,         // true = on pause the arm only lifts and hovers over its groove

  COVER_BLUR_DEG: 3.5,              // motion blur of the spinning cover, in degrees along the spin (0 = off)
  RPM_33: 200, RPM_45: 270,         // degrees per second (33⅓ rpm = 1.8 s per turn)
  INERTIA: {
    torque: 520,                    // deg/s² once the motor is at full torque
    torqueRamp: 0.22,               // s for the torque to build up (soft start, no jerk)
    friction: 70,                   // deg/s² bearing friction while coasting
    brake: 1.6,                     // extra slowing proportional to speed (electronic brake), 1/s
  },
  CUE: { lift: 0.32, drop: 0.62, swingMax: 36, swingGain: 2.6, swingMin: 5 },   // s, s, deg/s, 1/s, deg/s

  POLLING: { playing: 1500, paused: 4000, idle: 8000 },   // ms, used by the app (main.swift) between status reads

  FADER: { x: 318.02, knobW: 15.96, knobH: 16.33, yTop: 143.61, yBottom: 229.33, yRest: 186.84 },   // pitch fader = volume
  START_STOP: { x: 10.76, y: 235.64, w: 29.32, h: 21.89 },
  BTN33: [47.13, 251.6, 17.07, 6.68], BTN45: [65.68, 251.6, 17.07, 6.68],
  LED33: [60.67, 255.42], LED45: [79.23, 255.42],
  ENGRAVE: { x: 229, baseline: 254.6, maxW: 104 },   // engraved text on the plate (left edge, baseline, widest before it shrinks)
};
