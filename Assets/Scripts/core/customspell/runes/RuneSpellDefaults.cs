using System;
using System.Collections.Generic;

public static class RuneSpellDefaults {
    public static RuneSpellDraft FireBall() {
        return new RuneSpellDraft {
            name = "Fire Ball",
            words = "fire ball",
            version = 1,
            updatedAtUtc = DateTime.UtcNow.ToString("dd MMMM yy HH:mm"),
            board = new RuneBoardData {
                radius = 5,
                glyphs = new List<RunePlacedGlyph>() {
                    new() {
                        placementId = "27b32456b72e4bb8bea3dfd6f895f7c9",
                        glyphId = "OnHit",
                        anchor = new HexCoord {
                            q = -1,
                            r = 0,
                        },
                        rotation = 0
                    },
                    new() {
                        placementId = "5dfdee9dbbc349678eaf98048f560222",
                        glyphId = "Area",
                        anchor = new HexCoord {
                            q = 3,
                            r = -3,
                        },
                        rotation = 1
                    },
                    new() {
                        placementId = "001a9b88a794485a9d82416283ced038",
                        glyphId = "Area",
                        anchor = new HexCoord {
                            q = 3,
                            r = -2,
                        },
                        rotation = 1
                    },
                    new() {
                        placementId = "c683ec3a734a4bcf86ab4c54e53369ba",
                        glyphId = "Explosion",
                        anchor = new HexCoord {
                            q = 2,
                            r = 0,
                        },
                        rotation = 3
                    },
                    new() {
                        placementId = "ff3287e7c8d94f67b557407ad5185e8c",
                        glyphId = "Ball",
                        anchor = new HexCoord {
                            q = -1,
                            r = 0,
                        },
                        rotation = 0
                    },
                    new() {
                        placementId = "395d9119633c44afb61c97d3ba6c9cca",
                        glyphId = "Fire",
                        anchor = new HexCoord {
                            q = -1,
                            r = -2,
                        },
                        rotation = 1
                    },
                    new() {
                        placementId = "63fe07e21fa244389bc877c097558498",
                        glyphId = "Fire",
                        anchor = new HexCoord {
                            q = 2,
                            r = 0,
                        },
                        rotation = 0
                    },
                    new() {
                        placementId = "e4b93a7c8d9247f3bbd5b11b1bce5353",
                        glyphId = "Area",
                        anchor = new HexCoord {
                            q = 2,
                            r = -2,
                        },
                        rotation = 1
                    },
                },
                links = new List<RuneLink>(),
            }
        };
    }
    
    public static RuneSpellDraft ForceBolt() {
        return new RuneSpellDraft {
            name = "Force Bolt",
            words = "force bolt",
            version = 1,
            updatedAtUtc = DateTime.UtcNow.ToString("dd MMMM yy HH:mm"),
            board = new RuneBoardData {
                radius = 5,
                glyphs = new List<RunePlacedGlyph>() {
                    new() {
                        placementId = "27b32456b72e4bb8bea3dfd6f895f7c9",
                        glyphId = "OnHit",
                        anchor = new HexCoord {
                            q = 0,
                            r = 0,
                        },
                        rotation = 0
                    },
                    new() {
                        placementId = "5dfdee9dbbc349678eaf98048f560222",
                        glyphId = "Area",
                        anchor = new HexCoord {
                            q = 1,
                            r = 1,
                        },
                        rotation = 0
                    },
                    new() {
                        placementId = "fe1a5afb85f04203b89163b3de799b71",
                        glyphId = "Spiral",
                        anchor = new HexCoord {
                            q = -3,
                            r = -2,
                        },
                        rotation = 1
                    },
                    new() {
                        placementId = "820c937161d046fe8e720a7789e29fe6",
                        glyphId = "Bolt",
                        anchor = new HexCoord {
                            q = -1,
                            r = -1,
                        },
                        rotation = 0
                    },
                    new() {
                        placementId = "3c5adc0d3f66430a8abeed85c10febf5",
                        glyphId = "Explosion",
                        anchor = new HexCoord {
                            q = 3,
                            r = 0,
                        },
                        rotation = 3
                    },
                    new() {
                        placementId = "58d71a55e0404fe6ac5948173397b943",
                        glyphId = "Force",
                        anchor = new HexCoord {
                            q = -2,
                            r = -2,
                        },
                        rotation = 1
                    },
                    new() {
                        placementId = "2d4f089732ad42a592f3c7400a4792f1",
                        glyphId = "Copy",
                        anchor = new HexCoord {
                            q = 2,
                            r = -2,
                        },
                        rotation = 2
                    },
                    new() {
                        placementId = "90a235b544ee4a119326ada69d011421",
                        glyphId = "InstantSpawn",
                        anchor = new HexCoord {
                            q = 3,
                            r = -3,
                        },
                        rotation = 2
                    },
                    new() {
                        placementId = "363838a8f79f4a7c9879cae9c5dff706",
                        glyphId = "Force",
                        anchor = new HexCoord {
                            q = 3,
                            r = 0,
                        },
                        rotation = 0
                    },
                    new() {
                        placementId = "001a9b88a794485a9d82416283ced038",
                        glyphId = "Area",
                        anchor = new HexCoord {
                            q = 4,
                            r = -2,
                        },
                        rotation = 1
                    },
                },
                links = new List<RuneLink>(),
            }
        };
    }
}