using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Assimp;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using StbImageSharp;
using AssimpVector3D = Assimp.Vector3D;
using Matrix4x4 = System.Numerics.Matrix4x4;
using PixelFormat = Silk.NET.OpenGL.PixelFormat;
using PixelType = Silk.NET.OpenGL.PixelType;
using TextureWrapMode = Silk.NET.OpenGL.TextureWrapMode;

namespace Tutorial
{
    public class Program
    {
        private const string WeaponModelPath = "Assets/Res/Assets/Weapon/gun.fbx";
        private const string WeaponTexturePath = "Assets/Res/Assets/Weapon/w_ch_lv1_512.png";

        private static IWindow _window;
        private static IInputContext _input;
        private static GL _gl;

        private static Model _weapon;
        private static Mesh _floor;
        private static uint _weaponProgram;
        private static uint _solidProgram;
        private static uint _weaponTexture;
        private static readonly OrbitDragController _orbit = new OrbitDragController(DegreesToRadians(18.0f), DegreesToRadians(-8.0f));

        private static readonly Vector3 CameraPosition = new Vector3(0.0f, 1.2f, 4.2f);
        private static readonly Vector3 LightPosition = new Vector3(-2.8f, 3.6f, 2.2f);

        public static void Main(string[] args)
        {
            WindowOptions options = WindowOptions.Default;
            options.Size = new Vector2D<int>(1100, 720);
            options.Title = "FBX Weapon Renderer - gun.fbx";
            options.PreferredDepthBufferBits = 24;

            _window = Window.Create(options);
            _window.Load += OnLoad;
            _window.Update += OnUpdate;
            _window.Render += OnRender;
            _window.FramebufferResize += OnResize;
            _window.Closing += OnClose;
            _window.Run();
            _window.Dispose();
        }

        private static void OnLoad()
        {
            _gl = _window.CreateOpenGL();
            _gl.ClearColor(0.075f, 0.085f, 0.095f, 1.0f);
            _gl.Enable(EnableCap.DepthTest);
            _gl.Enable(EnableCap.CullFace);
            _gl.CullFace(GLEnum.Back);
            _gl.Enable(EnableCap.Blend);
            _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            _weaponProgram = CreateProgram(WeaponVertexShader, WeaponFragmentShader);
            _solidProgram = CreateProgram(SolidVertexShader, SolidFragmentShader);

            _weapon = LoadFbxModel(WeaponModelPath);
            _floor = CreateFloor();
            _weaponTexture = LoadTextureOrFallback(WeaponTexturePath);
            SetupMouseInput();
        }

        private static void OnUpdate(double dt)
        {
        }

        private static void OnRender(double dt)
        {
            _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

            float aspect = Math.Max(1, _window.FramebufferSize.X) / (float)Math.Max(1, _window.FramebufferSize.Y);
            Matrix4x4 view = Matrix4x4.CreateLookAt(CameraPosition, new Vector3(0.0f, 0.42f, 0.0f), Vector3.UnitY);
            Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfView(DegreesToRadians(42.0f), aspect, 0.1f, 100.0f);

            DrawFloor(view, projection);
            DrawWeaponShadow(view, projection);
            DrawWeapon(view, projection);
        }

        private static void DrawWeapon(Matrix4x4 view, Matrix4x4 projection)
        {
            Matrix4x4 model =
                Matrix4x4.CreateTranslation(-_weapon.Center) *
                Matrix4x4.CreateScale(_weapon.DisplayScale) *
                _orbit.ModelRotation *
                Matrix4x4.CreateTranslation(0.0f, 0.62f, 0.0f);

            _gl.UseProgram(_weaponProgram);
            SetMatrix4(_weaponProgram, "uModel", model);
            SetMatrix4(_weaponProgram, "uView", view);
            SetMatrix4(_weaponProgram, "uProjection", projection);
            SetVector3(_weaponProgram, "uLightPosition", LightPosition);
            SetVector3(_weaponProgram, "uViewPosition", CameraPosition);
            SetVector3(_weaponProgram, "uBaseTint", new Vector3(0.78f, 0.78f, 0.74f));
            _gl.Uniform1(_gl.GetUniformLocation(_weaponProgram, "uTexture"), 0);

            _gl.ActiveTexture(TextureUnit.Texture0);
            _gl.BindTexture(TextureTarget.Texture2D, _weaponTexture);
            _weapon.Draw(_gl);
            _gl.BindTexture(TextureTarget.Texture2D, 0);
        }

        private static void DrawWeaponShadow(Matrix4x4 view, Matrix4x4 projection)
        {
            Matrix4x4 model =
                Matrix4x4.CreateTranslation(-_weapon.Center) *
                Matrix4x4.CreateScale(_weapon.DisplayScale, 0.018f, _weapon.DisplayScale * 0.65f) *
                _orbit.ShadowRotation *
                Matrix4x4.CreateTranslation(0.15f, 0.024f, 0.18f);

            _gl.Disable(EnableCap.CullFace);
            _gl.DepthMask(false);
            _gl.UseProgram(_solidProgram);
            SetMatrix4(_solidProgram, "uModel", model);
            SetMatrix4(_solidProgram, "uView", view);
            SetMatrix4(_solidProgram, "uProjection", projection);
            _gl.Uniform4(_gl.GetUniformLocation(_solidProgram, "uColor"), 0.0f, 0.0f, 0.0f, 0.28f);
            _weapon.Draw(_gl);
            _gl.DepthMask(true);
            _gl.Enable(EnableCap.CullFace);
        }

        private static void SetupMouseInput()
        {
            _input = _window.CreateInput();
            if (_input.Mice.Count == 0)
            {
                return;
            }

            IMouse mouse = _input.Mice[0];
            mouse.MouseDown += (m, button) =>
            {
                if (button == MouseButton.Left)
                {
                    _orbit.BeginDrag(m.Position);
                }
            };

            mouse.MouseUp += (m, button) =>
            {
                if (button == MouseButton.Left)
                {
                    _orbit.EndDrag();
                }
            };

            mouse.MouseMove += (m, position) => _orbit.DragTo(position);
        }

        private static unsafe void DrawFloor(Matrix4x4 view, Matrix4x4 projection)
        {
            _gl.UseProgram(_solidProgram);
            SetMatrix4(_solidProgram, "uModel", Matrix4x4.Identity);
            SetMatrix4(_solidProgram, "uView", view);
            SetMatrix4(_solidProgram, "uProjection", projection);
            _gl.Uniform4(_gl.GetUniformLocation(_solidProgram, "uColor"), 0.22f, 0.235f, 0.25f, 1.0f);
            _floor.Draw(_gl);
        }

        private static Model LoadFbxModel(string path)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("Cannot find weapon model.", path);
            }

            using (AssimpContext importer = new AssimpContext())
            {
                const PostProcessSteps steps =
                    PostProcessSteps.Triangulate |
                    PostProcessSteps.JoinIdenticalVertices |
                    PostProcessSteps.GenerateSmoothNormals |
                    PostProcessSteps.FlipUVs |
                    PostProcessSteps.PreTransformVertices |
                    PostProcessSteps.ImproveCacheLocality;

                Scene scene = importer.ImportFile(path, steps);
                if (scene == null || scene.MeshCount == 0)
                {
                    throw new InvalidOperationException("FBX imported, but it contains no renderable meshes.");
                }

                List<Mesh> meshes = new List<Mesh>();
                Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

                foreach (Assimp.Mesh sourceMesh in scene.Meshes)
                {
                    Mesh mesh = UploadAssimpMesh(sourceMesh, ref min, ref max);
                    if (mesh.IndexCount > 0)
                    {
                        meshes.Add(mesh);
                    }
                }

                Vector3 size = max - min;
                float longestAxis = Math.Max(size.X, Math.Max(size.Y, size.Z));
                float displayScale = longestAxis > 0.0001f ? 2.4f / longestAxis : 1.0f;
                Vector3 center = (min + max) * 0.5f;

                return new Model(meshes, center, displayScale);
            }
        }

        private static unsafe Mesh UploadAssimpMesh(Assimp.Mesh sourceMesh, ref Vector3 min, ref Vector3 max)
        {
            bool hasNormals = sourceMesh.HasNormals;
            bool hasUv = sourceMesh.HasTextureCoords(0);
            float[] vertices = new float[sourceMesh.VertexCount * 8];
            int v = 0;

            for (int i = 0; i < sourceMesh.VertexCount; i++)
            {
                AssimpVector3D position = sourceMesh.Vertices[i];
                AssimpVector3D normal = hasNormals ? sourceMesh.Normals[i] : new AssimpVector3D(0.0f, 1.0f, 0.0f);
                AssimpVector3D uv = hasUv ? sourceMesh.TextureCoordinateChannels[0][i] : new AssimpVector3D(0.0f, 0.0f, 0.0f);

                min = Vector3.Min(min, new Vector3(position.X, position.Y, position.Z));
                max = Vector3.Max(max, new Vector3(position.X, position.Y, position.Z));

                vertices[v++] = position.X;
                vertices[v++] = position.Y;
                vertices[v++] = position.Z;
                vertices[v++] = normal.X;
                vertices[v++] = normal.Y;
                vertices[v++] = normal.Z;
                vertices[v++] = uv.X;
                vertices[v++] = uv.Y;
            }

            List<uint> indices = new List<uint>();
            foreach (Face face in sourceMesh.Faces)
            {
                if (face.IndexCount != 3)
                {
                    continue;
                }

                indices.Add((uint)face.Indices[0]);
                indices.Add((uint)face.Indices[1]);
                indices.Add((uint)face.Indices[2]);
            }

            return UploadMesh(vertices, indices.ToArray());
        }

        private static Mesh CreateFloor()
        {
            float[] vertices =
            {
                -3.2f, 0.0f, -2.1f, 0.0f, 1.0f, 0.0f, 0.0f, 0.0f,
                 3.2f, 0.0f, -2.1f, 0.0f, 1.0f, 0.0f, 1.0f, 0.0f,
                 3.2f, 0.0f,  2.1f, 0.0f, 1.0f, 0.0f, 1.0f, 1.0f,
                -3.2f, 0.0f,  2.1f, 0.0f, 1.0f, 0.0f, 0.0f, 1.0f
            };

            uint[] indices = { 0, 1, 2, 0, 2, 3 };
            return UploadMesh(vertices, indices);
        }

        private static unsafe Mesh UploadMesh(float[] vertices, uint[] indices)
        {
            uint vao = _gl.GenVertexArray();
            uint vbo = _gl.GenBuffer();
            uint ebo = _gl.GenBuffer();

            _gl.BindVertexArray(vao);
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo);
            fixed (float* data = vertices)
            {
                _gl.BufferData(BufferTargetARB.ArrayBuffer, new UIntPtr((uint)(vertices.Length * sizeof(float))), data, BufferUsageARB.StaticDraw);
            }

            _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, ebo);
            fixed (uint* data = indices)
            {
                _gl.BufferData(BufferTargetARB.ElementArrayBuffer, new UIntPtr((uint)(indices.Length * sizeof(uint))), data, BufferUsageARB.StaticDraw);
            }

            const uint stride = 8 * sizeof(float);
            _gl.EnableVertexAttribArray(0);
            _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);
            _gl.EnableVertexAttribArray(1);
            _gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, (void*)(3 * sizeof(float)));
            _gl.EnableVertexAttribArray(2);
            _gl.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, (void*)(6 * sizeof(float)));

            _gl.BindVertexArray(0);
            return new Mesh(vao, vbo, ebo, (uint)indices.Length);
        }

        private static unsafe uint LoadTextureOrFallback(string path)
        {
            uint texture = _gl.GenTexture();
            _gl.BindTexture(TextureTarget.Texture2D, texture);
            _gl.TextureParameter(texture, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);
            _gl.TextureParameter(texture, TextureParameterName.TextureWrapT, (int)TextureWrapMode.Repeat);
            _gl.TextureParameter(texture, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
            _gl.TextureParameter(texture, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);

            if (File.Exists(path) && new FileInfo(path).Length > 0)
            {
                ImageResult result = ImageResult.FromMemory(File.ReadAllBytes(path), ColorComponents.RedGreenBlueAlpha);
                fixed (byte* data = result.Data)
                {
                    _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba, (uint)result.Width, (uint)result.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, data);
                }
            }
            else
            {
                byte[] fallback =
                {
                    185, 184, 174, 255,  64,  68,  70, 255,
                     82,  86,  88, 255, 205, 202, 188, 255
                };

                fixed (byte* data = fallback)
                {
                    _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba, 2, 2, 0, PixelFormat.Rgba, PixelType.UnsignedByte, data);
                }
            }

            _gl.GenerateMipmap(TextureTarget.Texture2D);
            _gl.BindTexture(TextureTarget.Texture2D, 0);
            return texture;
        }

        private static uint CreateProgram(string vertexCode, string fragmentCode)
        {
            uint vertexShader = CompileShader(ShaderType.VertexShader, vertexCode);
            uint fragmentShader = CompileShader(ShaderType.FragmentShader, fragmentCode);
            uint program = _gl.CreateProgram();

            _gl.AttachShader(program, vertexShader);
            _gl.AttachShader(program, fragmentShader);
            _gl.LinkProgram(program);
            _gl.GetProgram(program, ProgramPropertyARB.LinkStatus, out int status);
            if (status != (int)GLEnum.True)
            {
                throw new Exception("Program failed to link: " + _gl.GetProgramInfoLog(program));
            }

            _gl.DetachShader(program, vertexShader);
            _gl.DetachShader(program, fragmentShader);
            _gl.DeleteShader(vertexShader);
            _gl.DeleteShader(fragmentShader);
            return program;
        }

        private static uint CompileShader(ShaderType type, string code)
        {
            uint shader = _gl.CreateShader(type);
            _gl.ShaderSource(shader, code);
            _gl.CompileShader(shader);
            _gl.GetShader(shader, ShaderParameterName.CompileStatus, out int status);
            if (status != (int)GLEnum.True)
            {
                throw new Exception(type + " failed to compile: " + _gl.GetShaderInfoLog(shader));
            }

            return shader;
        }

        private static unsafe void SetMatrix4(uint program, string name, Matrix4x4 value)
        {
            _gl.UniformMatrix4(_gl.GetUniformLocation(program, name), 1, false, (float*)&value);
        }

        private static void SetVector3(uint program, string name, Vector3 value)
        {
            _gl.Uniform3(_gl.GetUniformLocation(program, name), value.X, value.Y, value.Z);
        }

        private static void OnResize(Vector2D<int> size)
        {
            _gl.Viewport(0, 0, (uint)size.X, (uint)size.Y);
        }

        private static void OnClose()
        {
            if (_weapon != null)
            {
                _weapon.Dispose(_gl);
            }

            _floor.Dispose(_gl);
            _gl.DeleteTexture(_weaponTexture);
            _gl.DeleteProgram(_weaponProgram);
            _gl.DeleteProgram(_solidProgram);
            if (_input != null)
            {
                _input.Dispose();
            }
        }

        private static float DegreesToRadians(float degrees)
        {
            return degrees * Pi / 180.0f;
        }

        private const float Pi = 3.14159265358979323846f;

        private sealed class OrbitDragController
        {
            private const float Sensitivity = 0.009f;
            private readonly float _minPitch = DegreesToRadians(-80.0f);
            private readonly float _maxPitch = DegreesToRadians(80.0f);
            private bool _dragging;
            private Vector2 _lastPosition;
            private float _yaw;
            private float _pitch;

            public OrbitDragController(float initialYaw, float initialPitch)
            {
                _yaw = initialYaw;
                _pitch = initialPitch;
            }

            public Matrix4x4 ModelRotation
            {
                get
                {
                    return Matrix4x4.CreateRotationY(_yaw) * Matrix4x4.CreateRotationX(_pitch);
                }
            }

            public Matrix4x4 ShadowRotation
            {
                get
                {
                    return Matrix4x4.CreateRotationY(_yaw);
                }
            }

            public void BeginDrag(Vector2 position)
            {
                _dragging = true;
                _lastPosition = position;
            }

            public void DragTo(Vector2 position)
            {
                if (!_dragging)
                {
                    return;
                }

                Vector2 delta = position - _lastPosition;
                _lastPosition = position;
                _yaw += delta.X * Sensitivity;
                _pitch = Clamp(_pitch + delta.Y * Sensitivity, _minPitch, _maxPitch);
            }

            public void EndDrag()
            {
                _dragging = false;
            }

            private static float Clamp(float value, float min, float max)
            {
                if (value < min)
                {
                    return min;
                }

                if (value > max)
                {
                    return max;
                }

                return value;
            }
        }

        private sealed class Model
        {
            private readonly List<Mesh> _meshes;
            public readonly Vector3 Center;
            public readonly float DisplayScale;

            public Model(List<Mesh> meshes, Vector3 center, float displayScale)
            {
                _meshes = meshes;
                Center = center;
                DisplayScale = displayScale;
            }

            public void Draw(GL gl)
            {
                foreach (Mesh mesh in _meshes)
                {
                    mesh.Draw(gl);
                }
            }

            public void Dispose(GL gl)
            {
                foreach (Mesh mesh in _meshes)
                {
                    mesh.Dispose(gl);
                }
            }
        }

        private struct Mesh
        {
            public readonly uint Vao;
            public readonly uint Vbo;
            public readonly uint Ebo;
            public readonly uint IndexCount;

            public Mesh(uint vao, uint vbo, uint ebo, uint indexCount)
            {
                Vao = vao;
                Vbo = vbo;
                Ebo = ebo;
                IndexCount = indexCount;
            }

            public unsafe void Draw(GL gl)
            {
                gl.BindVertexArray(Vao);
                gl.DrawElements(GLEnum.Triangles, IndexCount, GLEnum.UnsignedInt, (void*)0);
                gl.BindVertexArray(0);
            }

            public void Dispose(GL gl)
            {
                gl.DeleteVertexArray(Vao);
                gl.DeleteBuffer(Vbo);
                gl.DeleteBuffer(Ebo);
            }
        }

        private const string WeaponVertexShader = @"
#version 330 core

layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec3 aNormal;
layout (location = 2) in vec2 aTexCoord;

out vec3 frag_position;
out vec3 frag_normal;
out vec2 frag_texCoord;

uniform mat4 uModel;
uniform mat4 uView;
uniform mat4 uProjection;

void main()
{
    vec4 worldPosition = uModel * vec4(aPosition, 1.0);
    frag_position = worldPosition.xyz;
    frag_normal = mat3(transpose(inverse(uModel))) * aNormal;
    frag_texCoord = aTexCoord;
    gl_Position = uProjection * uView * worldPosition;
}";

        private const string WeaponFragmentShader = @"
#version 330 core

in vec3 frag_position;
in vec3 frag_normal;
in vec2 frag_texCoord;

out vec4 out_color;

uniform sampler2D uTexture;
uniform vec3 uBaseTint;
uniform vec3 uLightPosition;
uniform vec3 uViewPosition;

void main()
{
    vec3 normal = normalize(frag_normal);
    vec3 lightDirection = normalize(uLightPosition - frag_position);
    vec3 viewDirection = normalize(uViewPosition - frag_position);
    vec3 halfDirection = normalize(lightDirection + viewDirection);

    vec3 albedo = texture(uTexture, frag_texCoord).rgb * uBaseTint;
    float diffuseAmount = max(dot(normal, lightDirection), 0.0);
    float specularAmount = pow(max(dot(normal, halfDirection), 0.0), 80.0);

    vec3 ambient = albedo * 0.22;
    vec3 diffuse = albedo * diffuseAmount;
    vec3 specular = vec3(0.9, 0.86, 0.74) * specularAmount * 0.75;
    out_color = vec4(ambient + diffuse + specular, 1.0);
}";

        private const string SolidVertexShader = @"
#version 330 core

layout (location = 0) in vec3 aPosition;

uniform mat4 uModel;
uniform mat4 uView;
uniform mat4 uProjection;

void main()
{
    gl_Position = uProjection * uView * uModel * vec4(aPosition, 1.0);
}";

        private const string SolidFragmentShader = @"
#version 330 core

out vec4 out_color;
uniform vec4 uColor;

void main()
{
    out_color = uColor;
}";
    }
}
