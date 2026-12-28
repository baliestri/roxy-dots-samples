{
  config,
  lib,
  pkgs,
  ...
}:

let
  inherit (pkgs.stdenv) hostPlatform;
  inherit (pkgs) dotnetCorePackages;

  solution = "Roxy.Samples.slnx";
  strideSolution = "Roxy.Samples.Stride.slnx";
  deviceFleet = "examples/Device.Fleet";
  epidemic = "examples/Epidemic";
  frontierCli = "examples/Frontier/Frontier.Cli/Frontier.Cli.csproj";
  frontierWasm = "examples/Frontier/Frontier.Wasm/Frontier.Wasm.csproj";
  frontierWeb = "examples/Frontier/Frontier.Web";
  games = "examples/MiniGames.Wasm/MiniGames.Wasm.csproj";
  spriteCrowd = "examples/Sprite.Crowd";
  modelCrowd = "examples/Model.Crowd";
  strideCrowd = "examples/Stride.Crowd";

  # The band that global.json asks for.
  sdk = dotnetCorePackages.sdk_10_0;
  band = "${lib.versions.majorMinor sdk.version}.${
    lib.substring 0 1 (lib.versions.patch sdk.version)
  }00";
  dotnet = dotnetCorePackages.combinePackages [
    sdk
    # The SDK is read-only, so `dotnet workload install` has to write to ~/.dotnet.
    (pkgs.writeTextDir "share/dotnet/metadata/workloads/${band}/userlocal" "")
  ];

  # Runs a ReSharper command on the modified (staged or not) and untracked C# files since HEAD, as `$changed`.
  # The Stride projects belong to Roxy.Samples.Stride.slnx, and CleanupCode fails when it finds nothing to clean.
  onChangedFiles = command: ''
    files=("*.cs" ":(exclude)*/Stride.Crowd*")
    tracked="$(git diff --name-only --diff-filter=d HEAD -- "''${files[@]}")"
    untracked="$(git ls-files --others --exclude-standard -- "''${files[@]}")"
    changed="$(printf '%s\n' "$tracked" "$untracked" | sed '/^$/d' | paste -sd ';')"
    if [[ -n $changed ]]; then
      dotnet tool restore
      ${command}
    else
      echo "No modified or new C# files."
    fi
  '';

  commands = {
    restore = "dotnet restore ${solution}";
    build = "dotnet build ${solution} -c Debug";
    buildRelease = "dotnet build ${solution} -c Release";
    test = "dotnet test --solution ${solution} -c Debug -- --minimum-expected-tests 1";
    testRelease = "dotnet test --solution ${solution} -c Release -- --minimum-expected-tests 1";
    format = ''
      ${onChangedFiles ''dotnet jb cleanupcode --profile="Built-in: Full Cleanup" --include="$changed" ${solution}''}
      git ls-files -z '*.md' | xargs -0 -r oxfmt --write
    '';
    inspect = onChangedFiles ''dotnet jb inspectcode ${solution} --include="$changed" --stdout --format=Text --no-build --properties:Configuration=Debug'';
    lint = ''
      git ls-files -z '*.sh' | xargs -0 shellcheck
      git ls-files -z '*.sh' | xargs -0 shfmt --diff --indent 2 --case-indent
      git ls-files -z '*.md' | xargs -0 -r oxfmt --check
    '';
    fleetSmoke = "dotnet run --project ${deviceFleet} -c Release -- --benchmark --rounds=1";
    epidemicSmoke = ''
      dotnet run --project ${epidemic} -c Release -- --agents=10000 --output=artifacts/epidemic-smoke
      dotnet run --project ${epidemic} -c Release -- --benchmark --days=5
    '';
    frontierCli = "dotnet run --project ${frontierCli} -c Release -- --seed 42 --ticks 600 --verify-snapshot";
    frontierWasm = ''
      dotnet publish ${frontierWasm} -c Release -o artifacts/wasm/frontier-browser-wasm
      node artifacts/wasm/frontier-browser-wasm/wwwroot/main.mjs
    '';
    frontierWebCheck = inFrontierWeb ''
      pnpm run check
      pnpm run build
    '';
    # The submodule has the package of Stride, and the first project has what the asset compiler needs on Linux.
    strideRestore = ''
      git submodule update --init
      dotnet restore external/roxy-dots/tests/Roxy.Entities.Stride.Smoke.Restore
      dotnet restore ${strideSolution}
    '';
  };

  # Frontier.Web serves the published Frontier.Wasm, and has its own packages, which pnpm installs from its lock file.
  inFrontierWeb = command: ''
    ${commands.frontierWasm}
    mkdir -p ${frontierWeb}/public
    rm -rf ${frontierWeb}/public/_framework
    cp -r artifacts/wasm/frontier-browser-wasm/wwwroot/_framework ${frontierWeb}/public/_framework
    cd ${frontierWeb}
    pnpm install --frozen-lockfile
    ${command}
  '';

  # The samples with a window look for these libraries by name, and libraries of the system do not load in this
  # environment. Mesa has the drivers, so a proprietary driver of the system is not used. On WSL, Mesa reaches the GPU
  # through the libraries in /usr/lib/wsl/lib.
  graphics = ''
    export LD_LIBRARY_PATH="${
      lib.makeLibraryPath [
        pkgs.icu
        pkgs.libglvnd
        pkgs.libx11
        pkgs.libxcursor
        pkgs.libxext
        pkgs.libxfixes
        pkgs.libxi
        pkgs.libxkbcommon
        pkgs.libxrandr
        pkgs.libxscrnsaver
        pkgs.mesa
        pkgs.openal
        pkgs.stdenv.cc.cc.lib
        pkgs.vulkan-loader
        pkgs.wayland
      ]
    }:/usr/lib/wsl/lib"
    export LIBGL_DRIVERS_PATH="${pkgs.mesa}/lib/dri"
    export __EGL_VENDOR_LIBRARY_FILENAMES="${pkgs.mesa}/share/glvnd/egl_vendor.d/50_mesa.json"
    export FONTCONFIG_FILE="${pkgs.makeFontsConf { fontDirectories = [ pkgs.liberation_ttf ]; }}"
  '';

  # A virtual display, and the software Vulkan driver (lavapipe).
  virtualDisplay = ''
    ${graphics}
    export PATH="${lib.makeBinPath [ pkgs.xvfb-run ]}:$PATH"
    export VK_DRIVER_FILES="${pkgs.mesa}/share/vulkan/icd.d/lvp_icd.x86_64.json"
  '';

  # Stride needs Vulkan 1.3, and dzn, the Vulkan driver of WSL, only has 1.2.
  runSample = project: ''
    ${graphics}
    export VK_DRIVER_FILES="$(printf '%s:' ${pkgs.mesa}/share/vulkan/icd.d/*.json)"
    export VK_LOADER_DRIVERS_DISABLE="dzn*"
    dotnet run --project ${project} -c Release
  '';

  task = description: exec: {
    inherit description;
    exec = "set -euo pipefail\n${exec}";
    cwd = config.devenv.root;
    showOutput = true;
  };
in
{
  languages.dotnet = {
    enable = true;
    package = dotnet;
  };

  packages = [
    pkgs.jq
    pkgs.nixfmt
    pkgs.nodejs
    pkgs.oxfmt
    pkgs.pnpm
    pkgs.shellcheck
    pkgs.shfmt
    pkgs.unzip
  ];

  tasks = {
    "roxy:restore" = task "Restore the packages of the solution" commands.restore;
    "roxy:build" = task "Build the solution in Debug" commands.build;
    "roxy:build-release" = task "Build the solution in Release" commands.buildRelease;
    "roxy:test" = task "Run all tests in Debug" commands.test;
    "roxy:test-release" = task "Run all tests in Release" commands.testRelease;
    "roxy:format" = task "Clean up the modified and new C# files, and the Markdown" commands.format;
    "roxy:inspect" = task "Inspect the modified and new C# files, after a Debug build" commands.inspect;
    "roxy:lint" = task "Check the shell scripts and the Markdown" commands.lint;
    "roxy:validate" =
      task
        "Build, inspect, format, lint, and test in Debug and Release, then check Device.Fleet, Epidemic, and Frontier, in this order"
        (
          lib.concatStringsSep "\n" [
            commands.build
            commands.inspect
            commands.format
            commands.lint
            commands.buildRelease
            commands.test
            commands.testRelease
            commands.frontierCli
            commands.fleetSmoke
            commands.epidemicSmoke
            commands.frontierWebCheck
          ]
        );
    "fleet:run" =
      task "Start the device fleet service with simulated devices" "dotnet run --project ${deviceFleet} -c Release";
    "fleet:benchmark" =
      task "Compare the device fleet in a World and in a concurrent dictionary" "dotnet run --project ${deviceFleet} -c Release -- --benchmark";
    "fleet:smoke" = task "Run a short benchmark of the device fleet" commands.fleetSmoke;
    "epidemic:run" =
      task "Simulate an epidemic with a million agents and write its curve and maps" "dotnet run --project ${epidemic} -c Release -- --output=artifacts/epidemic";
    "epidemic:benchmark" =
      task "Compare the ways of simulating the epidemic" "dotnet run --project ${epidemic} -c Release -- --benchmark";
    "epidemic:smoke" = task "Run a short epidemic and a short benchmark" commands.epidemicSmoke;
    "frontier:cli" = task "Run the native simulation and verify its snapshot" commands.frontierCli;
    "frontier:wasm" = task "Publish Frontier.Wasm and run it on Node.js" commands.frontierWasm;
    "frontier:web-check" = task "Check, test, and build Frontier.Web" commands.frontierWebCheck;
    "frontier:web-dev" = task "Serve Frontier.Web, and reload it when it changes" (
      inFrontierWeb "pnpm run dev"
    );
    "games:run" =
      task "Serve the mini-games for the browser" "dotnet run --project ${games} -c Release";
    "games:wasm" = task "Publish the mini-games for browser-wasm and run them on Node.js" ''
      dotnet publish ${games} -c Release -o artifacts/wasm/games-browser-wasm
      node artifacts/wasm/games-browser-wasm/wwwroot/main.mjs
    '';
    "games:wasm-aot" = task "Do the same with Emscripten AOT, which needs the wasm-tools workload" ''
      dotnet publish ${games} -c Release -p:WasmAot=true -o artifacts/wasm/games-browser-wasm-aot
      node artifacts/wasm/games-browser-wasm-aot/wwwroot/main.mjs
    '';
  }
  // lib.optionalAttrs hostPlatform.isLinux {
    "monogame:crowd" = task "Run the 2D crowd on MonoGame" (runSample "${spriteCrowd}/MonoGame.Crowd");
    "monogame:crowd3d" = task "Run the 3D crowd on MonoGame" (
      runSample "${modelCrowd}/MonoGame.Crowd3D"
    );
    "fna:crowd" = task "Run the 2D crowd on FNA" (runSample "${spriteCrowd}/Fna.Crowd");
    "fna:crowd3d" = task "Run the 3D crowd on FNA" (runSample "${modelCrowd}/Fna.Crowd3D");
  }
  // lib.optionalAttrs (hostPlatform.system == "x86_64-linux") {
    "godot:smoke" =
      task "Run the Godot crowd in headless Godot 4.8" "./.github/scripts/smoke-godot-crowd.sh";
    "monogame-fna:smoke" = task "Run the 2D and 3D crowds on MonoGame and FNA, without a GPU" ''
      ${virtualDisplay}
      for project in ${spriteCrowd}/{MonoGame.Crowd,Fna.Crowd} ${modelCrowd}/{MonoGame.Crowd3D,Fna.Crowd3D}; do
        dotnet build "$project" -c Release
      done
      ./.github/scripts/smoke-monogame-fna.sh
    '';
    "stride:restore" =
      task "Get the submodule, and restore the Stride solution and what its asset compiler needs" commands.strideRestore;
    "stride:crowd" = task "Run the Stride crowd" ''
      ${commands.strideRestore}
      ${runSample strideCrowd}
    '';
    "stride:validate" = task "Build, inspect, format, and test the Stride solution" ''
      ${commands.strideRestore}
      dotnet tool restore
      ${graphics}
      dotnet build ${strideSolution} -c Debug --no-restore
      ./.github/scripts/inspect-stride-crowd.sh
      dotnet build ${strideSolution} -c Release --no-restore
      dotnet test --project tests/Stride.Crowd.Tests -c Release --no-build -- --minimum-expected-tests 1
    '';
    "stride:smoke" = task "Run the Stride crowd without a GPU" ''
      ${commands.strideRestore}
      ${virtualDisplay}
      dotnet build ${strideCrowd} -c Release --no-restore
      ./.github/scripts/smoke-stride-crowd.sh
    '';
  };
}
