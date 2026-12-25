// VinylPlayer physics: platter inertia, cue lift/drop, tonearm angle <-> track progress.
window.VP_PHYSICS = function (cfg) {
  const D2R = Math.PI / 180;
  const clamp = (x, a, b) => Math.max(a, Math.min(b, x));
  const smooth = (t) => { t = clamp(t, 0, 1); return t * t * (3 - 2 * t); };

  function stylusAt(a) {
    const t = a * D2R, c = Math.cos(t), s = Math.sin(t), [sx, sy] = cfg.STYLUS, [px, py] = cfg.ARM_PIVOT;
    return [px + sx * c - sy * s, py + sx * s + sy * c];
  }
  const radiusAt = (a) => { const p = stylusAt(a); return Math.hypot(p[0] - cfg.PLATTER_CENTER[0], p[1] - cfg.PLATTER_CENTER[1]); };
  let aMin, rStart, rEnd;
  function recalibrate() {
    aMin = cfg.REST_ANGLE;
    for (let a = cfg.REST_ANGLE; a < cfg.REST_ANGLE + 120; a += 0.1) if (radiusAt(a) < radiusAt(aMin)) aMin = a;
    rStart = radiusAt(cfg.START_ANGLE); rEnd = radiusAt(cfg.END_ANGLE);
  }
  recalibrate();
  function angleForRadius(r) {
    let lo = cfg.REST_ANGLE, hi = aMin;
    for (let i = 0; i < 32; i++) { const m = (lo + hi) / 2; if (radiusAt(m) > r) lo = m; else hi = m; }
    return (lo + hi) / 2;
  }
  // groove pitch is constant, so the radius falls linearly with playing time
  const angleForProgress = (p) => angleForRadius(rStart + (rEnd - rStart) * clamp(p, 0, 1));
  const progressForAngle = (a) => clamp((rStart - radiusAt(a)) / (rStart - rEnd), 0, 1);
  const overGrooves = (a) => { const r = radiusAt(a); return r <= rStart + 2 && r >= rEnd - 2; };

  // platter: motor torque builds up, then braking + friction on stop (never a snap)
  function stepPlatter(p, dt, targetSpeed) {
    const I = cfg.INERTIA;
    if (targetSpeed > p.omega) {
      p.tOn += dt;
      p.omega = Math.min(targetSpeed, p.omega + I.torque * smooth(p.tOn / I.torqueRamp) * dt);
    } else {
      p.tOn = 0;
      const decel = (targetSpeed > 0 ? I.torque : I.friction + I.brake * p.omega);
      p.omega = Math.max(targetSpeed, p.omega - decel * dt);
    }
    if (p.omega < 0.01 && targetSpeed === 0) p.omega = 0;
    p.angle = (p.angle + p.omega * dt) % 360;
  }

  // tonearm: lift with the cue lever, swing, lower slowly; tiny moves (tracking) happen with the needle down
  function stepArm(arm, dt, target) {
    const C = cfg.CUE, diff = target - arm.angle;
    if (Math.abs(diff) > 0.6) {
      arm.lift = Math.min(1, arm.lift + dt / C.lift);
      if (arm.lift > 0.97) {
        const v = Math.sign(diff) * clamp(Math.abs(diff) * C.swingGain, C.swingMin, C.swingMax);
        arm.angle += Math.abs(v * dt) > Math.abs(diff) ? diff : v * dt;
      }
    } else {
      arm.angle += diff * Math.min(1, dt * 5);
      arm.lift = Math.max(0, arm.lift - dt / C.drop);
    }
    return Math.abs(diff) < 0.6 && arm.lift === 0;
  }

  return { stylusAt, radiusAt, angleForProgress, progressForAngle, overGrooves, stepPlatter, stepArm, recalibrate, clamp,
           get rStart() { return rStart; }, get rEnd() { return rEnd; } };
};
