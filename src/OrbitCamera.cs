using System;

struct Vec
{
    public double X, Y, Z;
    public Vec(double x, double y, double z) { X = x; Y = y; Z = z; }
    public static Vec operator +(Vec a, Vec b) { return new Vec(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
    public static Vec operator -(Vec a, Vec b) { return new Vec(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
    public static Vec operator *(Vec a, double k) { return new Vec(a.X * k, a.Y * k, a.Z * k); }
    public double Length { get { return Math.Sqrt(X * X + Y * Y + Z * Z); } }
}

// Turntable camera: yaw and pitch around a focal point. The model's up axis always stays up on screen.
class OrbitCamera
{
    const double ViewAngle = 30;
    Vec up = new Vec(0, 0, 1), front = new Vec(0, -1, 0);
    static readonly Vec side = new Vec(1, 0, 0);

    public Vec Focal;
    public double Distance = 1, FitDistance = 1, Yaw, Pitch;

    public OrbitCamera() { SetView("iso"); }

    public void SetUp(bool zUp)
    {
        up = zUp ? new Vec(0, 0, 1) : new Vec(0, 1, 0);
        front = zUp ? new Vec(0, -1, 0) : new Vec(0, 0, 1);
    }

    public void SetView(string name)
    {
        double yaw = 35, pitch = 25;
        switch (name)
        {
            case "front": yaw = 0; pitch = 0; break;
            case "back": yaw = 180; pitch = 0; break;
            case "right": yaw = 90; pitch = 0; break;
            case "left": yaw = -90; pitch = 0; break;
            case "top": yaw = 0; pitch = 90; break;
            case "bottom": yaw = 0; pitch = -90; break;
        }
        Yaw = yaw * Math.PI / 180;
        Pitch = pitch * Math.PI / 180;
    }

    Vec Horizontal { get { return front * Math.Cos(Yaw) + side * Math.Sin(Yaw); } }
    Vec Right { get { return side * Math.Cos(Yaw) - front * Math.Sin(Yaw); } }
    Vec Direction { get { return Horizontal * Math.Cos(Pitch) + up * Math.Sin(Pitch); } }
    Vec ScreenUp { get { return up * Math.Cos(Pitch) - Horizontal * Math.Sin(Pitch); } }

    double UnitsPerPixel(int height) { return 2 * Distance * Math.Tan(ViewAngle * Math.PI / 360) / Math.Max(1, height); }

    public void Rotate(double dx, double dy)
    {
        const double k = 0.0075;
        Yaw -= dx * k;
        Pitch = Math.Max(-Math.PI / 2, Math.Min(Math.PI / 2, Pitch + dy * k));
    }

    // The point grabbed on the focal plane stays exactly under the cursor.
    public void Pan(double dx, double dy, int height)
    {
        double u = UnitsPerPixel(height);
        Focal = Focal - Right * (dx * u) + ScreenUp * (dy * u);
    }

    public void Zoom(double notches, int x, int y, int width, int height)
    {
        double target = Math.Max(FitDistance * 0.002, Math.Min(FitDistance * 40, Distance * Math.Pow(0.85, notches)));
        double k = (1 - target / Distance) * UnitsPerPixel(height);
        Focal = Focal + Right * ((x - width / 2.0) * k) - ScreenUp * ((y - height / 2.0) * k);
        Distance = target;
    }

    public F3D.CameraState State
    {
        get
        {
            Vec p = Focal + Direction * Distance, u = ScreenUp;
            return new F3D.CameraState { px = p.X, py = p.Y, pz = p.Z, fx = Focal.X, fy = Focal.Y, fz = Focal.Z, ux = u.X, uy = u.Y, uz = u.Z, angle = ViewAngle };
        }
    }

    public void Fit(IntPtr camera)
    {
        Focal = new Vec(); Distance = 1;
        F3D.CameraState s = State;
        F3D.f3d_camera_set_state(camera, ref s);
        F3D.f3d_camera_reset_to_bounds(camera, 0.9);
        F3D.f3d_camera_get_state(camera, out s);
        Focal = new Vec(s.fx, s.fy, s.fz);
        Distance = (new Vec(s.px, s.py, s.pz) - Focal).Length;
        if (!(Distance > 0) || double.IsInfinity(Distance)) Distance = 1;
        FitDistance = Distance;
    }
}
