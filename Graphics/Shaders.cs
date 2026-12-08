using System.Text;
using Silk.NET.Shaderc;

namespace BlockCircuit.Graphics;

/// <summary>GLSL compiled to SPIR-V at startup.</summary>
static unsafe class Shaders
{
    public const string ImmediateVertex = """
        #version 450
        layout(location = 0) in vec3 position;
        layout(location = 1) in vec2 texCoord;
        layout(location = 2) in vec4 color;
        layout(push_constant) uniform Push { mat4 mvp; vec4 viewPosition; vec4 fogRange; } push;
        layout(location = 0) out vec2 uv;
        layout(location = 1) out vec4 tint;
        void main()
        {
            uv = texCoord;
            tint = color;
            gl_Position = push.mvp * vec4(position, 1.0);
        }
        """;

    // Fully transparent pixels are discarded so skin overlays never write depth.
    public const string ImmediateFragment = """
        #version 450
        layout(location = 0) in vec2 uv;
        layout(location = 1) in vec4 tint;
        layout(set = 0, binding = 0) uniform sampler2D image;
        layout(location = 0) out vec4 result;
        void main()
        {
            vec4 texel = texture(image, uv) * tint;
            if (texel.a < 0.004) discard;
            result = texel;
        }
        """;

    // Repeating the pixel tile in the fragment shader keeps a merged quad's
    // texture at one tile per block, without sampling a neighboring atlas tile.
    public const string ChunkVertex = """
        #version 450
        layout(location = 0) in vec3 position;
        layout(location = 1) in vec2 texCoord;
        layout(location = 2) in vec4 color;
        layout(push_constant) uniform Push { mat4 mvp; vec4 viewPosition; vec4 fogRange; } push;
        layout(location = 0) out vec2 voxelUV;
        layout(location = 1) out vec3 worldPosition;
        layout(location = 2) flat out vec3 tileAndShade;
        layout(location = 3) out float occlusion;
        void main()
        {
            voxelUV = texCoord;
            occlusion = color.a;
            // Chunk vertices are already in world space.
            worldPosition = position;
            tileAndShade = color.rgb;
            gl_Position = push.mvp * vec4(position, 1.0);
        }
        """;

    public const string ChunkFragment = """
        #version 450
        layout(location = 0) in vec2 voxelUV;
        layout(location = 1) in vec3 worldPosition;
        layout(location = 2) flat in vec3 tileAndShade;
        layout(location = 3) in float occlusion;
        layout(set = 0, binding = 0) uniform sampler2D atlas;
        layout(push_constant) uniform Push { mat4 mvp; vec4 viewPosition; vec4 fogRange; } push;
        layout(location = 0) out vec4 finalColor;
        void main()
        {
            vec2 tile = floor(tileAndShade.rg * 255.0 + 0.5);
            vec2 uv = (tile * 16.0 + 0.01 + fract(voxelUV) * 15.98) / 512.0;
            vec4 texel = textureLod(atlas, uv, 0.0);

            // Flat normals from world-space derivatives need no extra vertex buffer.
            // Framebuffer Y points down here, hence dFdy before dFdx.
            vec3 normal = normalize(cross(dFdy(worldPosition), dFdx(worldPosition)));
            if (texel.a < 0.01) discard;
            if (!gl_FrontFacing) normal = -normal;
            vec3 sunlight = normalize(vec3(-0.45, 0.82, 0.30));
            float diffuse = max(dot(normal, sunlight), 0.0);
            float sky = normal.y * 0.5 + 0.5;
            vec3 ambient = mix(vec3(0.31, 0.34, 0.42), vec3(0.58, 0.65, 0.72), sky);
            vec3 illumination = ambient + vec3(1.0, 0.90, 0.72) * diffuse * 0.53;

            // Stable block IDs: only existing emissive materials bypass face lighting.
            float materialId = floor((tile.y * 32.0 + tile.x) / 4.0);
            float variant = mod(tile.y * 32.0 + tile.x, 4.0);
            bool emissive = (materialId == 8.0 && variant == 3.0) ||
                materialId == 108.0 || materialId == 109.0 || materialId == 113.0;
            vec3 cell = floor(worldPosition - normal * 0.001);
            float grain = fract(sin(dot(cell, vec3(12.9898, 78.233, 37.719))) * 43758.5453);
            vec3 lit = texel.rgb * illumination * occlusion * (0.985 + 0.03 * grain);
            if (emissive) lit = texel.rgb * 1.08;

            if (texel.a < 0.99)
            {
                vec3 viewDirection = normalize(push.viewPosition.xyz - worldPosition);
                vec3 halfDirection = normalize(sunlight + viewDirection);
                float highlight = pow(max(dot(normal, halfDirection), 0.0), 48.0);
                lit += vec3(1.0, 0.95, 0.84) * highlight * 0.24;
            }

            // Smooth atmospheric perspective matches DrawSky's horizon color.
            float haze = smoothstep(push.fogRange.x, push.fogRange.y, length(push.viewPosition.xyz - worldPosition));
            vec3 horizon = vec3(171.0, 201.0, 214.0) / 255.0;
            finalColor = vec4(mix(clamp(lit, 0.0, 1.0), horizon, haze), texel.a);
        }
        """;

    public static byte[] Compile(string source, bool vertex)
    {
        var api = Shaderc.GetApi();
        var compiler = api.CompilerInitialize();
        try
        {
            var text = Encoding.UTF8.GetBytes(source);
            var name = "shader\0"u8.ToArray();
            var entry = "main\0"u8.ToArray();
            fixed (byte* code = text)
            fixed (byte* file = name)
            fixed (byte* main = entry)
            {
                var result = api.CompileIntoSpv(compiler, code, (nuint)text.Length,
                    vertex ? ShaderKind.VertexShader : ShaderKind.FragmentShader, file, main, null);
                try
                {
                    if (api.ResultGetCompilationStatus(result) != CompilationStatus.Success)
                        throw new InvalidOperationException("Shader compilation failed: " + api.ResultGetErrorMessageS(result));
                    return new ReadOnlySpan<byte>(api.ResultGetBytes(result), (int)api.ResultGetLength(result)).ToArray();
                }
                finally { api.ResultRelease(result); }
            }
        }
        finally { api.CompilerRelease(compiler); }
    }
}
